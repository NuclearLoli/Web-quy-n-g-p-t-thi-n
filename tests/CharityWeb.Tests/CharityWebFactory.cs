using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CharityWeb.Tests;

public class CharityWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestDbName = "CharityDonationDB_Test";

    public string ConnectionString =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={TestDbName};Trusted_Connection=True;TrustServerCertificate=True;";

    public async Task InitializeAsync()
    {
        var repoRoot = FindRepoRoot();
        var schemaSql = await File.ReadAllTextAsync(Path.Combine(repoRoot, "database", "schema.sql"));
        var seedSql = await File.ReadAllTextAsync(Path.Combine(repoRoot, "database", "seed.sql"));

        schemaSql = schemaSql.Replace("CharityDonationDB", TestDbName, StringComparison.Ordinal);
        seedSql = seedSql.Replace("CharityDonationDB", TestDbName, StringComparison.Ordinal);

        await using var conn = new SqlConnection("Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
        await conn.OpenAsync();

        await ExecuteGoBatchesAsync(conn, schemaSql);
        await ExecuteGoBatchesAsync(conn, seedSql);
    }

    public new async Task DisposeAsync()
    {
        try
        {
            await using var conn = new SqlConnection("Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            await conn.OpenAsync();
            var dropSql = $@"
                IF DB_ID(N'{TestDbName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{TestDbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{TestDbName}];
                END";
            await using var cmd = new SqlCommand(dropSql, conn);
            await cmd.ExecuteNonQueryAsync();
        }
        catch
        {
            // Ignore cleanup errors if server is shutting down
        }

        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString
            });
        });
    }

    public static async Task<string> ExtractAntiForgeryTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var match = Regex.Match(html, @"name=""__RequestVerificationToken""\s+type=""hidden""\s+value=""([^""]+)""");
        if (!match.Success)
            match = Regex.Match(html, @"value=""([^""]+)""\s+name=""__RequestVerificationToken""");
        Assert.True(match.Success, $"Could not find __RequestVerificationToken on {url}");
        return match.Groups[1].Value;
    }

    public static async Task LoginAsAsync(HttpClient client, string email, string password = "123456")
    {
        var token = await ExtractAntiForgeryTokenAsync(client, "/Account/Login");
        var res = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = email,
            ["Password"] = password
        }));
        Assert.True((int)res.StatusCode is 200 or 302, $"Login failed for {email}: {res.StatusCode}");
    }

    private static async Task ExecuteGoBatchesAsync(SqlConnection conn, string script)
    {
        var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        foreach (var batch in batches)
        {
            var trimmed = batch.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;
            await using var cmd = new SqlCommand(trimmed, conn);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CharityDonation.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate CharityDonation.sln");
    }
}
