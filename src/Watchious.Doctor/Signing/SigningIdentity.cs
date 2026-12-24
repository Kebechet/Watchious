using System.Security.Cryptography.X509Certificates;

namespace Watchious.Doctor.Signing;

/// <summary>A certificate with its private key in the Mac's keychain, as describe-signing.py prints it.</summary>
/// <param name="Fingerprint">SHA-1, which codesign takes as the name of an identity.</param>
/// <param name="Certificate">The certificate itself, in base64.</param>
public sealed record SigningIdentity(string Fingerprint, string Name, string? Certificate = null)
{
    private const string OrganizationalUnit = "2.5.4.11";

    /// <summary>What codesign calls a signature without a certificate. Only a simulator and a test take it.</summary>
    public static readonly SigningIdentity AdHoc = new("-", "-");

    /// <summary>The identifier of the Apple developer team.</summary>
    public string? Team
    {
        get
        {
            if (Certificate is null)
            {
                return null;
            }

            using var certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(Certificate));
            return certificate.SubjectName.EnumerateRelativeDistinguishedNames()
                .FirstOrDefault(name => !name.HasMultipleElements && name.GetSingleElementType().Value == OrganizationalUnit)
                ?.GetSingleElementValue();
        }
    }

    public bool IsForDevelopment => Name.StartsWith("Apple Development", StringComparison.Ordinal) || Name.StartsWith("iPhone Developer", StringComparison.Ordinal);

    /// <summary>Whether CodesignKey names it: by its fingerprint or, as for codesign, by a part of its name.</summary>
    public bool IsNamed(string key)
    {
        return string.Equals(Fingerprint, key, StringComparison.OrdinalIgnoreCase) || Name.Contains(key, StringComparison.Ordinal);
    }
}
