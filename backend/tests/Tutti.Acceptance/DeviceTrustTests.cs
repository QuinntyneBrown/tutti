// Traces to: L2-077 (AC1: the Certificate part's name, expiry and fingerprint, and Download certificate in DER)
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Tutti.Acceptance.Support;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

public class DeviceTrustTests
{
    /// <summary>A local CA like the installer's, written where the installer keeps it: tls/ca.pem in the data folder, beside its key.</summary>
    private static X509Certificate2 InstallAuthority(TestNode node)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Tutti Local CA (quinn)", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        var notAfter = new DateTimeOffset(2036, 12, 18, 9, 30, 0, TimeSpan.Zero);
        var ca = request.CreateSelfSigned(notAfter.AddYears(-10), notAfter);
        var tls = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "tls")).FullName;
        File.WriteAllText(Path.Combine(tls, "ca.pem"), ca.ExportCertificatePem());
        File.WriteAllText(Path.Combine(tls, "ca-key.pem"), key.ExportPkcs8PrivateKeyPem());
        return ca;
    }

    private static string Fingerprint(byte[] der) => string.Join(':', SHA256.HashData(der).Select(b => b.ToString("X2")));

    // L2-077 AC1
    [Fact]
    public async Task The_network_section_names_the_authority_with_its_expiry_and_fingerprint()
    {
        await using var node = new TestNode();
        var ca = InstallAuthority(node);
        var owner = await node.CreateSessionClientAsync();

        var certificate = (await owner.GetFromJsonAsync<JsonElement>("/api/node/network")).GetProperty("certificate");

        Assert.Equal("Tutti Local CA (quinn)", certificate.GetProperty("name").GetString());
        Assert.Equal("tutti-ca.crt", certificate.GetProperty("file").GetString());
        Assert.Equal(new DateTimeOffset(2036, 12, 18, 9, 30, 0, TimeSpan.Zero), certificate.GetProperty("validUntil").GetDateTimeOffset());
        Assert.Equal(Fingerprint(ca.RawData), certificate.GetProperty("fingerprint").GetString());
        Assert.Matches("^([0-9A-F]{2}:){31}[0-9A-F]{2}$", certificate.GetProperty("fingerprint").GetString()!);
    }

    // L2-077 AC1: Download certificate saves tutti-ca.crt in DER.
    [Fact]
    public async Task Download_certificate_saves_the_authority_in_der_and_never_its_key()
    {
        await using var node = new TestNode();
        var ca = InstallAuthority(node);
        var owner = await node.CreateSessionClientAsync();

        var response = await owner.GetAsync("/api/node/network/certificate");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/x-x509-ca-cert", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("tutti-ca.crt", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var der = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(ca.RawData, der);
        Assert.DoesNotContain("PRIVATE KEY", System.Text.Encoding.ASCII.GetString(der));
    }

    [Fact]
    public async Task Without_an_authority_there_is_no_certificate_to_show_or_download()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();

        var network = await owner.GetFromJsonAsync<JsonElement>("/api/node/network");
        Assert.True(!network.TryGetProperty("certificate", out var c) || c.ValueKind == JsonValueKind.Null);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/node/network/certificate")).StatusCode);
    }

    [Fact]
    public async Task Only_the_owner_downloads_it_from_the_app()
    {
        await using var node = new TestNode();
        InstallAuthority(node);
        var (token, _) = await TokenAsync(node, "Kitchen tablet");

        Assert.Equal(HttpStatusCode.Forbidden, (await Bearer(node, token).GetAsync("/api/node/network/certificate")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync("/api/node/network/certificate")).StatusCode);
    }
}
