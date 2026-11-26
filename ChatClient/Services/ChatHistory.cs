using System.Text;
using ChatApp.Shared;

namespace ChatClient.Services;

/// <summary>
/// İstemcinin bu oturumda gördüğü mesajları tutar ve istenirse metin dosyasına kaydeder.
/// </summary>
public class ChatHistory
{
    private readonly List<string> _lines = new();

    public int Count => _lines.Count;

    /// <summary>Ekranda gösterilen satırı geçmişe ekler.</summary>
    public void AddLine(string displayLine) => _lines.Add(displayLine);

    public void Add(ChatMessage message) => AddLine(message.ToDisplayString());

    public void Clear() => _lines.Clear();

    public static string DefaultFileName(string username) =>
        $"chat_history_{username}_{DateTime.Now:yyyyMMdd_HHmmss}.txt";

    /// <exception cref="IOException">Dosya yazılamazsa.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yoksa.</exception>
    public void SaveToFile(string path)
    {
        using var writer = new StreamWriter(path, append: false, Encoding.UTF8);
        writer.WriteLine($"YMH219 Chat - Mesaj geçmişi ({DateTime.Now:yyyy-MM-dd HH:mm})");
        writer.WriteLine(new string('-', 50));
        foreach (string line in _lines)
            writer.WriteLine(line);
    }
}
