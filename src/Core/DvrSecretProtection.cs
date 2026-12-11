using System.Security.Cryptography;
using System.Text;

namespace IslasEscritorio.Core;

public static class DvrSecretProtection
{
    public static string Protect(string secret)
    {
        if (string.IsNullOrEmpty(secret)) return "";
        byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(cipher);
    }

    public static string Unprotect(string protectedSecret)
    {
        if (string.IsNullOrWhiteSpace(protectedSecret)) return "";
        try
        {
            byte[] clear = ProtectedData.Unprotect(Convert.FromBase64String(protectedSecret), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(clear);
        }
        catch (CryptographicException) { return ""; }
        catch (FormatException) { return ""; }
    }
}
