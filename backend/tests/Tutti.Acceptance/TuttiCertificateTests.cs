// Traces to: L2-082 (AC1-AC4: the tutti certificate option)
using Tutti.Acceptance.Support;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

/// <summary>
/// <c>tutti --cacert</c> and <c>TUTTI_CA_CERT</c> against a node behind TLS whose certificate comes from an authority
/// this computer does not trust (L2-082).
/// </summary>
public sealed class TuttiCertificateTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly TestAuthority _authority = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-cacert-").FullName;
    private TlsProxy? _tls;

    public async ValueTask DisposeAsync()
    {
        if (_tls is not null) await _tls.DisposeAsync();
        _authority.Dispose();
        await _node.DisposeAsync();
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private const string Untrusted =
        "The certificate of localhost is not trusted. Pass --cacert <file> with Tutti's certificate authority, which you can download in Tutti, under Clients & network, then Network.";

    private async Task<(string Url, string Token)> StartAsync(string certificateFor = "localhost")
    {
        var http = _node.OnRealPort();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        _tls = new TlsProxy(http, _authority.Issue(certificateFor));
        return (_tls.Address(), token);
    }

    private Task<TuttiCliTests.Run> TuttiAsync(string token, string url, string[] args, string? caCertVariable = null)
    {
        var environment = new Dictionary<string, string> { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = url };
        if (caCertVariable is not null) environment["TUTTI_CA_CERT"] = caCertVariable;
        return TuttiCliTests.TuttiAsync(args, environment, _folder);
    }

    // L2-082 AC1
    [Fact]
    public async Task Without_cacert_an_untrusted_certificate_exits_5_with_how_to_trust_it()
    {
        var (url, token) = await StartAsync();
        var run = await TuttiAsync(token, url, ["jobs"]);
        Assert.Equal(5, run.Exit);
        Assert.Equal(Untrusted, run.Err.Trim());
    }

    // L2-082 AC2
    [Fact]
    public async Task With_the_authority_in_PEM_or_DER_by_option_or_variable_it_succeeds()
    {
        var (url, token) = await StartAsync();
        _authority.Write(_folder, "tutti-ca.pem");
        var der = _authority.Write(_folder, "tutti-ca.crt", der: true);

        var pem = await TuttiAsync(token, url, ["jobs", "--cacert", "tutti-ca.pem"]);
        Assert.True(pem.Exit == 0, pem.Err);

        var variable = await TuttiAsync(token, url, ["jobs"], caCertVariable: der);
        Assert.True(variable.Exit == 0, variable.Err);

        var submit = await TuttiAsync(token, url, ["--cacert", "tutti-ca.pem", "submit", "Summarise the README"]);
        Assert.True(submit.Exit == 0, submit.Err);
        Assert.True(Guid.TryParse(submit.Out.Trim(), out _));
    }

    // L2-082 AC2: the option wins over the variable.
    [Fact]
    public async Task The_option_wins_over_the_variable()
    {
        var (url, token) = await StartAsync();
        _authority.Write(_folder, "tutti-ca.pem");
        using var other = new TestAuthority("Someone else's CA");
        var wrong = other.Write(_folder, "other-ca.pem");

        Assert.Equal(0, (await TuttiAsync(token, url, ["jobs", "--cacert", "tutti-ca.pem"], caCertVariable: wrong)).Exit);
        Assert.Equal(5, (await TuttiAsync(token, url, ["jobs"], caCertVariable: wrong)).Exit);
    }

    // L2-082 AC3
    [Fact]
    public async Task A_different_authority_exits_5_and_a_file_that_is_not_a_certificate_exits_2()
    {
        var (url, token) = await StartAsync();
        using var other = new TestAuthority("Someone else's CA");
        other.Write(_folder, "other-ca.pem");
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "not a certificate");

        var wrong = await TuttiAsync(token, url, ["jobs", "--cacert", "other-ca.pem"]);
        Assert.Equal(5, wrong.Exit);
        Assert.Equal(Untrusted, wrong.Err.Trim());

        var notCertificate = await TuttiAsync(token, url, ["jobs", "--cacert", "notes.txt"]);
        Assert.Equal(2, notCertificate.Exit);
        Assert.Equal("notes.txt is not a certificate in PEM or DER.", notCertificate.Err.Trim());

        var missing = await TuttiAsync(token, url, ["jobs", "--cacert", "missing.pem"]);
        Assert.Equal(2, missing.Exit);
        Assert.Equal("Can't read missing.pem: there is no such file.", missing.Err.Trim());
    }

    // L2-082 AC4
    [Fact]
    public async Task A_certificate_from_the_trusted_authority_for_another_host_name_exits_5()
    {
        var (url, token) = await StartAsync(certificateFor: "other-mac.local");
        _authority.Write(_folder, "tutti-ca.pem");

        var run = await TuttiAsync(token, url, ["jobs", "--cacert", "tutti-ca.pem"]);

        Assert.Equal(5, run.Exit);
        Assert.Equal(Untrusted, run.Err.Trim());
    }

    [Fact]
    public async Task There_is_no_option_to_skip_the_check()
    {
        foreach (var option in new[] { "--insecure", "-k", "--no-verify" })
        {
            var run = await TuttiAsync("tutti_unused", "https://localhost:9", ["jobs", option]);
            Assert.Equal(2, run.Exit);
        }
    }
}
