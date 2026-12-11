using System.Security.Cryptography;
using System.Text;

namespace AnnualR.Services;

// Same algorithm as MockData.Hash. When the real database is connected,
// change Verify to match how your teammate stores passwords.
public static class PasswordService
{
    public static bool Verify(string password, string storedHash)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
        return hash == storedHash;
    }
}
