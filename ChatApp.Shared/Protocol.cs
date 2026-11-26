namespace ChatApp.Shared;

/// <summary>Sunucu ve istemcinin ortak kullandığı sabitler.</summary>
public static class Protocol
{
    public const int DefaultPort = 5000;
    public const string ServerName = "Sunucu";
    public const int MaxUsernameLength = 20;
    public const int MaxMessageLength = 500;

    /// <summary>Kullanıcı adının geçerli olup olmadığını kontrol eder.</summary>
    public static bool IsValidUsername(string? username, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(username))
            error = "Kullanıcı adı boş olamaz.";
        else if (username.Trim().Length > MaxUsernameLength)
            error = $"Kullanıcı adı en fazla {MaxUsernameLength} karakter olabilir.";
        else if (username.Trim().Equals(ServerName, StringComparison.OrdinalIgnoreCase))
            error = "Bu kullanıcı adı ayrılmıştır.";
        return error.Length == 0;
    }
}
