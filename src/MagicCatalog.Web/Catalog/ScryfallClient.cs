using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text.Json;

namespace MagicCatalog.Web.Catalog;

public sealed record BulkFile(DateTimeOffset UpdatedAt, string JsonlDownloadUri, long CompressedSize);

/// <summary>Scryfall non risponde, risponde con un errore o manda dati incompleti. Il messaggio è per l'utente.</summary>
public sealed class ScryfallException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Unico punto che contatta Scryfall. Usa una sola chiamata API per aggiornamento, quindi molto sotto il limite
/// di 10 al secondo; i file su *.scryfall.io non hanno limiti.
/// </summary>
public sealed class ScryfallClient(IHttpClientFactory clients, TimeProvider time)
{
    public const string HttpClientName = "scryfall";

    private static readonly JsonSerializerOptions Json =
        new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StallTimeout = TimeSpan.FromMinutes(2);

    private readonly SemaphoreSlim _imageSlots = new(8);
    private DateTimeOffset _pausedUntil;

    public static void Configure(HttpClient client)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version!.ToString(2);
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"MagicCatalog/{version}");
        // Il file del catalogo si legge a flusso: questo limite riguarda solo l'inizio della risposta.
        client.Timeout = TimeSpan.FromSeconds(30);
    }

    public async Task<BulkFile> GetAllCardsFileAsync(CancellationToken cancel)
    {
        using var response = await SendAsync(new Uri("https://api.scryfall.com/bulk-data"), "application/json", cancel);
        var list = await response.Content.ReadFromJsonAsync<BulkList>(Json, cancel);
        var file = list?.Data.SingleOrDefault(item => item.Type == "all_cards");
        return file?.JsonlDownloadUri is { } address
            ? new BulkFile(file.UpdatedAt.ToUniversalTime(), address, file.CompressedSize)
            : throw new ScryfallException("Scryfall non indica il file del catalogo.");
    }

    /// <summary>Legge le carte una alla volta. Dà errore alla fine se il file era incompleto.</summary>
    public async IAsyncEnumerable<ScryfallCard> ReadCardsAsync(
        BulkFile file, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
    {
        using var response = await SendAsync(FileAddress(file.JsonlDownloadUri), "*/*", cancel);
        await using var download = new CountingStream(await response.Content.ReadAsStreamAsync(cancel), StallTimeout);
        await using var content = new GZipStream(download, CompressionMode.Decompress);
        await foreach (var card in JsonSerializer.DeserializeAsyncEnumerable<ScryfallCard>(
            content, topLevelValues: true, Json, cancel))
        {
            if (card is not null)
            {
                yield return card;
            }
        }

        await download.CopyToAsync(Stream.Null, cancel);
        if (download.Count != file.CompressedSize)
        {
            throw new ScryfallException("Il file del catalogo è arrivato incompleto.");
        }
    }

    public async Task<byte[]> DownloadImageAsync(string address, CancellationToken cancel)
    {
        await _imageSlots.WaitAsync(cancel);
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(Pause);
            using var response = await SendAsync(FileAddress(address), "image/jpeg", limit.Token);
            var bytes = await response.Content.ReadAsByteArrayAsync(limit.Token);
            return response.Content.Headers.ContentType?.MediaType == "image/jpeg" && bytes.Length > 0
                ? bytes
                : throw new ScryfallException("Scryfall non ha restituito un'immagine.");
        }
        catch (Exception error) when (!cancel.IsCancellationRequested
            && error is OperationCanceledException or HttpRequestException or IOException)
        {
            throw new ScryfallException("Scryfall non risponde.", error);
        }
        finally
        {
            _imageSlots.Release();
        }
    }

    private static Uri FileAddress(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.EndsWith(".scryfall.io", StringComparison.OrdinalIgnoreCase)
            ? uri
            : throw new ScryfallException("L'indirizzo del file non è di Scryfall.");

    private async Task<HttpResponseMessage> SendAsync(Uri address, string accept, CancellationToken cancel)
    {
        if (time.GetUtcNow() < _pausedUntil)
        {
            throw new ScryfallException("Scryfall non è disponibile in questo momento.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd(accept);
        HttpResponseMessage response;
        try
        {
            response = await clients.CreateClient(HttpClientName)
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
        }
        catch (Exception error) when (error is HttpRequestException
            || (error is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            // Senza pausa ogni immagine della pagina aspetterebbe da sola lo stesso errore.
            _pausedUntil = time.GetUtcNow() + Pause;
            throw new ScryfallException("Scryfall non risponde.", error);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                // Insistere dopo un 429 può portare al blocco permanente.
                var requested = response.Headers.RetryAfter?.Delta ?? TimeSpan.Zero;
                _pausedUntil = time.GetUtcNow() + (requested > Pause ? requested : Pause);
            }

            throw new ScryfallException($"Scryfall ha risposto con l'errore {(int)response.StatusCode}.");
        }
    }

    private sealed record BulkList(BulkItem[] Data);

    private sealed record BulkItem(string Type, DateTimeOffset UpdatedAt, string? JsonlDownloadUri, long CompressedSize);

    /// <summary>Conta i byte ricevuti e interrompe la lettura se la connessione resta ferma.</summary>
    private sealed class CountingStream(Stream inner, TimeSpan stallTimeout) : Stream
    {
        public long Count { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancel = default)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(stallTimeout);
            try
            {
                var read = await inner.ReadAsync(buffer, limit.Token);
                Count += read;
                return read;
            }
            catch (Exception error) when (!cancel.IsCancellationRequested
                && error is OperationCanceledException or HttpRequestException or IOException)
            {
                throw new ScryfallException("Il download del catalogo si è interrotto.", error);
            }
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancel) =>
            ReadAsync(buffer.AsMemory(offset, count), cancel).AsTask();

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
