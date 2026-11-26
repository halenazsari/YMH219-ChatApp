using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChatApp.Shared;

/// <summary>
/// Ağ üzerinden gönderilen mesaj. Her mesaj tek satırlık JSON olarak yazılır
/// (StreamWriter.WriteLine / StreamReader.ReadLine ile satır satır okunur).
/// </summary>
public class ChatMessage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public MessageType Type { get; set; }
    public string Sender { get; set; } = "";
    public string? Target { get; set; }
    public string Text { get; set; } = "";
    public List<string>? Users { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;

    public string Serialize() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Satırı mesaja çevirir; geçersiz veri gelirse null döner.</summary>
    public static ChatMessage? Deserialize(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<ChatMessage>(line, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Kolay oluşturma için yardımcı (factory) metotlar
    public static ChatMessage Join(string username) => new() { Type = MessageType.Join, Sender = username };
    public static ChatMessage JoinAccepted(string username) => new() { Type = MessageType.JoinAccepted, Sender = Protocol.ServerName, Text = username };
    public static ChatMessage JoinRejected(string reason) => new() { Type = MessageType.JoinRejected, Sender = Protocol.ServerName, Text = reason };
    public static ChatMessage Chat(string sender, string text) => new() { Type = MessageType.Chat, Sender = sender, Text = text };
    public static ChatMessage Private(string sender, string target, string text) => new() { Type = MessageType.Private, Sender = sender, Target = target, Text = text };
    public static ChatMessage SystemNotice(string text) => new() { Type = MessageType.System, Sender = Protocol.ServerName, Text = text };
    public static ChatMessage UserList(List<string> users) => new() { Type = MessageType.UserList, Sender = Protocol.ServerName, Users = users };
    public static ChatMessage Leave(string username) => new() { Type = MessageType.Leave, Sender = username };

    /// <summary>Mesajın ekranda ve geçmiş dosyasında görünen hali.</summary>
    public string ToDisplayString() => Type switch
    {
        MessageType.Chat => $"[{Timestamp:HH:mm:ss}] {Sender}: {Text}",
        MessageType.Private => $"[{Timestamp:HH:mm:ss}] (Özel) {Sender} → {Target}: {Text}",
        _ => $"[{Timestamp:HH:mm:ss}] *** {Text}"
    };
}
