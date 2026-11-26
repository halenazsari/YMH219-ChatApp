using System.Net.Sockets;
using System.Text;
using ChatApp.Shared;

namespace ChatClient.Network;

/// <summary>
/// İstemci tarafı bağlantı: sunucuya bağlanır, mesaj gönderir ve arka planda gelen mesajları dinler.
/// Olaylar arka plan iş parçacığından tetiklenebilir.
/// </summary>
public sealed class ChatClientConnection : IDisposable
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    private TcpClient? _tcpClient;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cts;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public string Username { get; private set; } = "";
    public bool IsConnected { get; private set; }

    /// <summary>Sunucudan bir mesaj geldiğinde tetiklenir.</summary>
    public event EventHandler<ChatMessage>? MessageReceived;

    /// <summary>Bağlantı kullanıcı istemeden koptuğunda tetiklenir (parametre: sebep).</summary>
    public event EventHandler<string>? ConnectionLost;

    /// <summary>
    /// Sunucuya bağlanır ve kullanıcı adıyla katılma isteği gönderir.
    /// </summary>
    /// <exception cref="SocketException">Sunucuya ulaşılamazsa.</exception>
    /// <exception cref="TimeoutException">Sunucu zamanında yanıt vermezse.</exception>
    /// <exception cref="InvalidOperationException">Sunucu katılmayı reddederse.</exception>
    public async Task ConnectAsync(string host, int port, string username)
    {
        if (IsConnected)
            throw new InvalidOperationException("Zaten bağlısınız.");

        try
        {
            using var timeout = new CancellationTokenSource(ConnectTimeout);
            _tcpClient = new TcpClient();
            await _tcpClient.ConnectAsync(host, port, timeout.Token);

            NetworkStream stream = _tcpClient.GetStream();
            _reader = new StreamReader(stream, Encoding.UTF8);
            _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

            await _writer.WriteLineAsync(ChatMessage.Join(username).Serialize());

            string? line = await _reader.ReadLineAsync(timeout.Token);
            ChatMessage? response = line is null ? null : ChatMessage.Deserialize(line);

            if (response?.Type == MessageType.JoinRejected)
                throw new InvalidOperationException(response.Text);
            if (response?.Type != MessageType.JoinAccepted)
                throw new InvalidOperationException("Sunucudan geçersiz yanıt alındı.");
        }
        catch (OperationCanceledException)
        {
            Close();
            throw new TimeoutException("Sunucu zamanında yanıt vermedi.");
        }
        catch
        {
            Close();
            throw;
        }

        Username = username;
        IsConnected = true;
        _cts = new CancellationTokenSource();
        _ = ReceiveLoopAsync(_reader!, _cts.Token);
    }

    /// <summary>Odadaki herkese mesaj gönderir.</summary>
    public Task SendChatAsync(string text) => SendAsync(ChatMessage.Chat(Username, text));

    /// <summary>Yalnızca hedef kullanıcıya özel mesaj gönderir.</summary>
    public Task SendPrivateAsync(string target, string text) => SendAsync(ChatMessage.Private(Username, target, text));

    private async Task SendAsync(ChatMessage message)
    {
        if (!IsConnected || _writer is null)
            throw new InvalidOperationException("Sunucuya bağlı değilsiniz.");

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

    /// <summary>Sunucuya ayrılma bildirimi gönderir ve bağlantıyı kapatır.</summary>
    public async Task DisconnectAsync()
    {
        if (!IsConnected)
            return;

        try
        {
            await SendAsync(ChatMessage.Leave(Username));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Bağlantı zaten kopmuşsa ayrılma mesajı gönderilemez; sorun değil
        }
        Close();
    }

    private async Task ReceiveLoopAsync(StreamReader reader, CancellationToken token)
    {
        string? lostReason = null;
        try
        {
            while (!token.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(token);
                if (line is null)
                {
                    lostReason = "Sunucu bağlantıyı kapattı.";
                    break;
                }

                var message = ChatMessage.Deserialize(line);
                if (message is not null)
                    MessageReceived?.Invoke(this, message);
            }
        }
        catch (OperationCanceledException) { }               // Kullanıcı bağlantıyı kesti
        catch (ObjectDisposedException) { }                  // Bağlantı kapatıldı
        catch (IOException ex) { lostReason = $"Bağlantı koptu: {ex.Message}"; }

        if (lostReason is not null && IsConnected)
        {
            Close();
            ConnectionLost?.Invoke(this, lostReason);
        }
    }

    private void Close()
    {
        IsConnected = false;
        _cts?.Cancel();
        _reader?.Dispose();
        _writer?.Dispose();
        _tcpClient?.Close();
        _reader = null;
        _writer = null;
        _tcpClient = null;
    }

    public void Dispose()
    {
        Close();
        _writeLock.Dispose();
    }
}
