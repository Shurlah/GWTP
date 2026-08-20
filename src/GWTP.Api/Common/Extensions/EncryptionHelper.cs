using System.Security.Cryptography;
using System.Text;

namespace GWTP.Api.Common.Extensions;

public static class EncryptionHelper
{
    public static string Encrypt(string plainText, string keyMaterial)
    {
        using var aes = Aes.Create();
        aes.Key = DeriveKey(keyMaterial);
        aes.GenerateIV();

        using var encryptor = aes.CreateEncryptor();
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        var result = new byte[aes.IV.Length + cipherBytes.Length];
        aes.IV.CopyTo(result, 0);
        cipherBytes.CopyTo(result, aes.IV.Length);

        return Convert.ToBase64String(result);
    }

    public static string Decrypt(string cipherText, string keyMaterial)
    {
        var data = Convert.FromBase64String(cipherText);

        using var aes = Aes.Create();
        aes.Key = DeriveKey(keyMaterial);

        var iv = new byte[aes.BlockSize / 8];
        var cipher = new byte[data.Length - iv.Length];
        Array.Copy(data, 0, iv, 0, iv.Length);
        Array.Copy(data, iv.Length, cipher, 0, cipher.Length);
        aes.IV = iv;

        using var decryptor = aes.CreateDecryptor();
        var plainBytes = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
        return Encoding.UTF8.GetString(plainBytes);
    }

    // Derive a 32-byte AES key from arbitrary-length key material
    private static byte[] DeriveKey(string keyMaterial) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial));
}
