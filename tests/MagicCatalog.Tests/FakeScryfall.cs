using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MagicCatalog.Tests;

/// <summary>
/// Risponde al posto di Scryfall con le carte vere salvate in Data/all-cards-sample.jsonl.gz.
/// Il campione contiene 24 carte: 22 da importare, una in tedesco e una solo digitale da scartare.
/// </summary>
public sealed class FakeScryfall : HttpMessageHandler
{
    public const int SampleSize = 22;

    // Un JPEG valido di 1 x 1 pixel.
    private static readonly byte[] Jpeg = Convert.FromBase64String("/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAFA3PEY8MlBGQUZaVVBfeMiCeG5uePWvuZHI////////////////////////////////////////////////////2wBDAVVaWnhpeOuCguv/////////////////////////////////////////////////////////////////////////wAARCAABAAEDASIAAhEBAxEB/8QAFQABAQAAAAAAAAAAAAAAAAAAAAT/xAAUEAEAAAAAAAAAAAAAAAAAAAAA/8QAFAEBAAAAAAAAAAAAAAAAAAAAAP/EABQRAQAAAAAAAAAAAAAAAAAAAAD/2gAMAwEAAhEDEQA/AIgAf//Z");

    public DateTimeOffset UpdatedAt { get; set; } = new(2026, 12, 31, 10, 22, 13, 245, TimeSpan.Zero);
    public List<JsonObject> Cards { get; } = ReadSample();
    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Se impostato, ogni richiesta riceve questo errore.</summary>
    public HttpStatusCode? Failure { get; set; }

    /// <summary>Se vero, accetta le richieste ma non risponde mai.</summary>
    public bool Silent { get; set; }

    /// <summary>Quanta parte del file del catalogo arriva davvero.</summary>
    public double DeliveredShare { get; set; } = 1;

    public IEnumerable<Uri> ImageRequests =>
        Requests.Select(request => request.RequestUri!).Where(uri => uri.Host == "cards.scryfall.io");

    public JsonObject Card(string set, string number, string language) => Cards.Single(card =>
        (string?)card["set"] == set && (string?)card["collector_number"] == number && (string?)card["lang"] == language);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        Requests.Enqueue(request);
        if (Silent)
        {
            await Task.Delay(Timeout.Infinite, cancel);
        }

        if (Failure is { } status)
        {
            return new HttpResponseMessage(status);
        }

        var file = Compress();
        HttpContent? content = request.RequestUri!.Host switch
        {
            "api.scryfall.com" when request.RequestUri.AbsolutePath == "/bulk-data" => JsonContent(file.Length),
            "data.scryfall.io" => new ByteArrayContent(file[..(int)(file.Length * DeliveredShare)]),
            "cards.scryfall.io" => new ByteArrayContent(Jpeg)
            {
                Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") },
            },
            _ => null,
        };
        return content is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private StringContent JsonContent(int size) => new(JsonSerializer.Serialize(new
    {
        @object = "list",
        data = new object[]
        {
            new { type = "default_cards", updated_at = UpdatedAt, jsonl_download_uri = "https://data.scryfall.io/altro", compressed_size = 1 },
            new { type = "all_cards", updated_at = UpdatedAt, jsonl_download_uri = "https://data.scryfall.io/all-cards.jsonl.gz", compressed_size = size },
        },
    }), Encoding.UTF8, "application/json");

    private byte[] Compress()
    {
        using var result = new MemoryStream();
        using (var gzip = new GZipStream(result, CompressionLevel.Fastest))
        using (var writer = new StreamWriter(gzip))
        {
            foreach (var card in Cards)
            {
                writer.Write(card.ToJsonString() + "\n");
            }
        }

        return result.ToArray();
    }

    private static List<JsonObject> ReadSample()
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Data", "all-cards-sample.jsonl.gz"));
        using var reader = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        return [.. reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonNode.Parse(line)!.AsObject())];
    }
}
