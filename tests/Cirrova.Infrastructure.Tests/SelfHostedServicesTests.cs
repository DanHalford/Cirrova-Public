using System.Text;
using Cirrova.Infrastructure.Email;
using Cirrova.Infrastructure.Reporting;
using Microsoft.Extensions.Configuration;

namespace Cirrova.Infrastructure.Tests;

public class LocalReportStorageServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cirrova-tests", Guid.NewGuid().ToString("N"));

    private LocalReportStorageService CreateService() =>
        new(new StorageOptions { LocalPath = _root });

    [Fact]
    public async Task Upload_read_and_delete_round_trip()
    {
        var storage = CreateService();
        var orgId = Guid.NewGuid();
        var reportId = Guid.NewGuid();
        var runId = Guid.NewGuid();

        var path = await storage.UploadAsync(orgId, reportId, runId, new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n")));

        Assert.Equal($"{orgId}/{reportId}/{runId}.csv", path);
        Assert.Equal("a,b\n1,2\n", await storage.ReadAsync(path));

        await using (var stream = await storage.OpenReadAsync(path))
        using (var reader = new StreamReader(stream))
            Assert.Equal("a,b\n1,2\n", await reader.ReadToEndAsync());

        await storage.DeleteAsync(path);
        Assert.False(File.Exists(Path.Combine(_root, path)));
    }

    [Theory]
    [InlineData("../outside.csv")]
    [InlineData("../../etc/passwd")]
    public async Task Paths_outside_the_folder_are_refused(string path)
    {
        var storage = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() => storage.ReadAsync(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}

public class EmailOptionsTests
{
    private static EmailOptions Build(Dictionary<string, string?> values) =>
        EmailOptions.FromConfiguration(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

    [Fact]
    public void Nothing_configured_turns_email_off()
    {
        Assert.Equal(EmailProvider.None, Build([]).ResolvedProvider);
    }

    [Fact]
    public void Smtp_host_selects_smtp()
    {
        var options = Build(new() { ["Cirrova:Email:Smtp:Host"] = "smtp.example.com" });

        Assert.Equal(EmailProvider.Smtp, options.ResolvedProvider);
        Assert.Equal(587, options.Smtp.Port);
    }

    [Fact]
    public void Graph_credentials_select_graph_when_no_smtp()
    {
        var options = Build(new()
        {
            ["Cirrova:Email:TenantId"] = "t",
            ["Cirrova:Email:ClientId"] = "c",
            ["Cirrova:Email:ClientSecret"] = "s",
        });

        Assert.Equal(EmailProvider.Graph, options.ResolvedProvider);
    }

    [Fact]
    public void Explicit_provider_without_its_settings_is_off()
    {
        var options = Build(new()
        {
            ["Cirrova:Email:Provider"] = "Graph",
            ["Cirrova:Email:Smtp:Host"] = "smtp.example.com",
        });

        Assert.Equal(EmailProvider.None, options.ResolvedProvider);
    }
}

public class EmailTemplateAssetTests
{
    [Fact]
    public void Templates_load_images_from_the_app_url()
    {
        EmailTemplateRenderer.AssetBaseUrl = "https://cirrova.example.com";

        var html = EmailTemplateRenderer.Render("test.html", new Dictionary<string, string>
        {
            ["organisation_name"] = "Org",
            ["sender_address"] = "noreply@example.com",
        });

        Assert.Contains("https://cirrova.example.com/images/", html);
        Assert.DoesNotContain("{{asset_base_url}}", html);
        Assert.DoesNotContain("cirrova.io", html);
    }
}
