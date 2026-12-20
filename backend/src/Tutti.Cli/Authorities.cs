using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Tutti.Cli;

/// <summary>
/// Trust for Tutti's certificate (L2-082): what the system trusts, and also the authority in <c>--cacert</c> or
/// <c>TUTTI_CA_CERT</c>, PEM or DER. The host name is always checked; nothing turns the check off.
/// </summary>
public static class Authorities
{
    /// <summary>The authority in <paramref name="file"/>, read from the working folder; wrong usage names the file.</summary>
    public static X509Certificate2 Read(string file, CliContext context)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(Path.Combine(context.WorkingDirectory, file));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw CliFailure.Usage($"Can't read {file}: there is no such file.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw CliFailure.Usage($"Can't read {file}: {e.Message}");
        }
        try
        {
            var text = System.Text.Encoding.ASCII.GetString(bytes);
            return text.Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal)
                ? X509Certificate2.CreateFromPem(text)
                : X509CertificateLoader.LoadCertificate(bytes);
        }
        catch (CryptographicException)
        {
            throw CliFailure.Usage($"{file} is not a certificate in PEM or DER.");
        }
    }

    /// <summary>
    /// Accepts what the system accepts; and, when the only problem is the chain, a chain that ends at
    /// <paramref name="authority"/>. A name that doesn't match is never accepted.
    /// </summary>
    public static RemoteCertificateValidationCallback Trusting(X509Certificate2 authority) => (_, certificate, chain, errors) =>
    {
        if (errors == SslPolicyErrors.None) return true;
        if (errors != SslPolicyErrors.RemoteCertificateChainErrors || certificate is null) return false;
        using var custom = new X509Chain();
        custom.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        custom.ChainPolicy.CustomTrustStore.Add(authority);
        // Tutti's local authority publishes no revocation list.
        custom.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        foreach (var element in chain?.ChainElements ?? (IEnumerable<X509ChainElement>)[])
            custom.ChainPolicy.ExtraStore.Add(element.Certificate);
        using var leaf = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        return custom.Build(leaf);
    };
}
