using System;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace PotholeAlert.Api.Security;

// The three values we get when we create a new key. A "record" is a short way to declare
// a class that only holds values: it gives us a constructor and read-only properties for free.
//   Key    = the full secret. Shown to the client ONCE, never stored.
//   Prefix = the first characters of the key. Safe to store; helps us recognise a key.
//   Hash   = the SHA-256 hash of the key. This is what we store in the database.
public record GeneratedApiKey(string Key, string Prefix, string Hash);

// "static" means we never create an object of this class; we call ApiKeyGenerator.Generate() directly.
public static class ApiKeyGenerator
{
    // Every key starts with this, so people can tell at a glance what it is
    // (and secret-scanning tools can spot a leaked key).
    private const string KeyMarker = "pk_";

    // How many characters of the key we keep as the prefix: "pk_" plus 9 more.
    // The database column allows 20, so 12 fits.
    private const int PrefixLength = 12;

    // How many random bytes go into a key. 32 bytes = 256 bits of randomness,
    // far too many combinations for anyone to guess.
    private const int RandomByteCount = 32;

    // Creates a brand-new key together with its prefix and hash.
    public static GeneratedApiKey Generate()
    {
        // RandomNumberGenerator is the operating system's cryptographically secure random source.
        // We deliberately do NOT use System.Random: its output is predictable, so it's unsafe for secrets.
        byte[] randomBytes = RandomNumberGenerator.GetBytes(RandomByteCount);

        // Turn the raw bytes into text using "Base64Url": letters, digits, '-' and '_' only,
        // so the key is safe to put in a header or a URL. 32 bytes become 43 characters.
        string key = KeyMarker + Base64Url.EncodeToString(randomBytes);

        // Substring(0, 12) = "start at position 0, take 12 characters".
        string prefix = key.Substring(0, PrefixLength);

        return new GeneratedApiKey(key, prefix, Hash(key));
    }

    // Turns a key into its SHA-256 hash, written as 64 hexadecimal characters.
    // The same input ALWAYS gives the same output, which is how we match an incoming key to a stored hash.
    // It can't be reversed: from the hash you can't recover the key.
    public static string Hash(string key)
    {
        // Text -> bytes (UTF-8), hash the bytes, then bytes -> hex text.
        byte[] keyBytes = Encoding.UTF8.GetBytes(key);
        byte[] hashBytes = SHA256.HashData(keyBytes);
        return Convert.ToHexString(hashBytes);
    }
}