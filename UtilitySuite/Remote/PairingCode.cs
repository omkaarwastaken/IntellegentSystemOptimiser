using System.Security.Cryptography;
using System.Text;

namespace UtilitySuite.Remote;

// The one-time code that's shown on one PC and typed into the other.
//
// It's never sent. Each PC proves it knows the code, mixed with both certificates as that PC sees them. If another
// computer sits in the middle, the two PCs see different certificates and the proofs don't match. Working the code out
// from a proof would take far longer than the few minutes it's valid, because each guess is deliberately slow.
public static class PairingCode
{
    public const int Length = 8;
    public const int SaltLength = 16;

    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ"; // without 0/O and 1/I/L, which look alike
    private const int Slowness = 600_000;

    public static string New() => RandomNumberGenerator.GetString(Alphabet, Length);

    // "K7QF-3M9T" is easier to read out and type than "K7QF3M9T".
    public static string Display(string code) => $"{code[..4]}-{code[4..]}";

    // What the user typed, without dashes, spaces or lower case. Null if it can't be a code.
    public static string? Read(string typed)
    {
        var code = new string(typed.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        return code.Length == Length && code.All(Alphabet.Contains) ? code : null;
    }

    public static byte[] Prove(string code, byte[] salt, bool byMainPc, string mainFingerprint, string helperFingerprint)
    {
        var key = Rfc2898DeriveBytes.Pbkdf2(code, salt, Slowness, HashAlgorithmName.SHA256, 32);
        return HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{(byMainPc ? "main" : "helper")}|{mainFingerprint}|{helperFingerprint}"));
    }

    public static bool Matches(byte[] expected, byte[]? actual) => actual != null && CryptographicOperations.FixedTimeEquals(expected, actual);
}
