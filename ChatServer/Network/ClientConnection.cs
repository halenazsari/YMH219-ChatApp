using System.Net.Sockets;
using System.Text;
using ChatApp.Shared;

namespace ChatServer.Network;

/// <summary>
/// Sunucuya bağlı tek bir istemciyi temsil eder: TCP bağlantısı, okuma/yazma akışları
/// ve istemcinin temel bilgileri (kullanıcı adı, adres, bağlanma zamanı).
/// </summary>
public sealed class ClientConnection : IDisposable
{
    private readonly TcpClient _tcpClient;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1); // Aynı anda tek yazma işlemi

    public string Username { get; set; } = "";
    public string RemoteEndPoint { get; }
    public DateTime ConnectedAt { get; } = DateTime.Now;

    public ClientConnection(TcpClient tcpClient)
    {
        _tcpClient = tcpClient;
        NetworkStream stream = tcpClient.GetStream();
        _reader = new StreamReader(stream, Encoding.UTF8);
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        RemoteEndPoint = tcpClient.Client.RemoteEndPoint?.ToString() ?? "bilinmiyor";
    }

    /// <summary>Bir satır (bir mesaj) okur. Bağlantı kapandıysa null döner.</summary>
    public async Task<ChatMessage?> ReadMessageAsync(CancellationToken token)
    {
        while (true)
        {
            string? line = await _reader.ReadLineAsync(token);
            if (line is null)
                return null;

            var message = ChatMessage.Deserialize(line);
            if (message is not null)
                return message;
            // Geçersiz satırlar yok sayılır, bir sonrakine geçilir
        }
    }

    public async Task SendAsync(ChatMessage message)
    {
        await _writeLock.WaitAsync();
        try
        {
            await _writer.WriteLineAsync(message.Serialize());
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Dispose()
    {
        _reader.Dispose();
        _writer.Dispose();
        _tcpClient.Close();
        _writeLock.Dispose();
    }
}
