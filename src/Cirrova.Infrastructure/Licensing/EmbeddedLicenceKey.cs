namespace Cirrova.Infrastructure.Licensing;

/// <summary>
/// Holds the ES256 public key used to verify Cirrova licence files.
///
/// After running <c>Cirrova.LicenceGenerator generate-key</c>, paste the full contents of
/// <c>cirrova-public.pem</c> into <see cref="PublicKeyPem"/> before building a release.
/// The private key must never appear here — keep it offline and use it only with the generator.
///
/// The inline config override (<c>Cirrova:Licence:PublicKey</c>) always takes precedence,
/// which allows a different key pair to be used in development without modifying this file.
/// </summary>
internal static class EmbeddedLicenceKey
{
    /// <summary>
    /// Production ES256 public key in SPKI PEM format.
    /// Empty until populated with the output of <c>generate-key</c>.
    /// </summary>
    internal const string PublicKeyPem = "-----BEGIN PUBLIC KEY-----\nMFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEmw6pyo5NKPfKcdsAwE1+tcaiuQn0\nFaCOWcYG62zPX7Gu/uRYo0iJdYuLA4G3SU84C3o1ViyjEAjMUgGAmq0WNQ==\n-----END PUBLIC KEY-----";
}
