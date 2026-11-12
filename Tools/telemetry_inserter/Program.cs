using System;
using Microsoft.Data.SqlClient;

class Program
{
    static int Main(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("ConnectionStrings__MyDatabase") ?? "Server=localhost;Database=store_app;Trusted_Connection=True;TrustServerCertificate=True;";
        Console.WriteLine($"Using connection: {conn}");
        try
        {
            using var c = new SqlConnection(conn);
            c.Open();
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO dbo.tbl_ai_telemetry (Id, CompanyId, UserId, Prompt, ResponseSnippet, TokensEstimated, CreatedAt) VALUES (NEWID(), 'TESTCO', 'testuser', 'Hello test from inserter', 'Test response', 7, GETUTCDATE())";
                var inserted = cmd.ExecuteNonQuery();
                Console.WriteLine($"Inserted rows: {inserted}");

                cmd.CommandText = "SELECT TOP 5 Id, CompanyId, UserId, Prompt, ResponseSnippet, TokensEstimated, CreatedAt FROM dbo.tbl_ai_telemetry WHERE CompanyId='TESTCO' ORDER BY CreatedAt DESC";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var id = reader.GetGuid(0);
                    var company = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    var user = reader.IsDBNull(2) ? "" : reader.GetString(2);
                    var prompt = reader.IsDBNull(3) ? "" : reader.GetString(3);
                    var snippet = reader.IsDBNull(4) ? "" : reader.GetString(4);
                    var tokens = reader.IsDBNull(5) ? 0 : reader.GetInt32(5);
                    var created = reader.IsDBNull(6) ? DateTime.MinValue : reader.GetDateTime(6);
                    Console.WriteLine($"{id} | {company} | {user} | {prompt} | {snippet} | {tokens} | {created}");
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Error: " + ex);
            return 2;
        }
    }
}
