using System.Security.Cryptography;
using Auth.Application;
using Auth.Domain;
using Microsoft.AspNetCore.Identity;

namespace Auth.Infrastructure;

internal sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> hasher = new();
    private readonly User dummy = new();
    private readonly string dummyHash;

    public PasswordService() => dummyHash = hasher.HashPassword(dummy, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    public string Hash(User user, string password) => hasher.HashPassword(user, password);

    public bool Verify(User? user, string password)
    {
        try
        {
            var result = hasher.VerifyHashedPassword(user ?? dummy, user?.PasswordHash ?? dummyHash, password);
            return user is not null && result != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            // Legacy plaintext values are not accepted as password hashes.
            return false;
        }
    }
}
