namespace TheatreBeta.Api.Features.Auth;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string SigningKey { get; set; } = "";
    public int ExpirationMinutes { get; set; } = 30;

    public byte[] GetSigningKey()
    {
        byte[] key;
        try { key = Convert.FromBase64String(SigningKey); }
        catch (FormatException) { throw new InvalidOperationException("JwtSettings:SigningKey must be a Base64-encoded random key."); }
        if (key.Length < 32)
            throw new InvalidOperationException("JwtSettings:SigningKey must decode to at least 32 bytes.");
        return key;
    }
}
