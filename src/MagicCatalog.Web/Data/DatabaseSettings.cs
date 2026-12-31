using Npgsql;

namespace MagicCatalog.Web.Data;

public static class DatabaseSettings
{
    /// <summary>
    /// Compone la stringa di connessione dalla sezione "Database". I valori restano separati
    /// perché una password può contenere caratteri che in una stringa di connessione hanno un significato.
    /// </summary>
    public static string BuildConnectionString(IConfiguration configuration)
    {
        var section = configuration.GetSection("Database");
        return new NpgsqlConnectionStringBuilder
        {
            Host = section["Host"],
            Port = section.GetValue("Port", NpgsqlConnection.DefaultPort),
            Database = section["Name"],
            Username = section["Username"],
            Password = section["Password"],
            // Kerberos non è usato: senza questa riga il log mostra un errore perché manca la sua libreria.
            GssEncryptionMode = GssEncryptionMode.Disable,
        }.ConnectionString;
    }

    /// <summary>Indica se l'errore dipende dal database fermo o irraggiungibile.</summary>
    public static bool IsDatabaseUnavailable(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is NpgsqlException { IsTransient: true })
            {
                return true;
            }
        }

        return false;
    }
}
