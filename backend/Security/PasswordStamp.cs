using System.Security.Cryptography;
using System.Text;

namespace Invigilo.Api.Security;

/// <summary>
/// A short fingerprint of the stored password hash, carried in every access token. It changes with each new
/// password, so a token issued before a reset can be refused. The hash itself never leaves the server.
/// </summary>
public static class PasswordStamp
{
    private const int Length = 16;

    public static string Of(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)))[..Length];
}
