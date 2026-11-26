using System.Net;
using System.Net.Sockets;
using ChatApp.Shared;

namespace ChatServer.Network;

/// <summary>
/// TcpListener ile istemci bağlantılarını kabul eden ve mesajları dağıtan sunucu.
/// Arayüzden bağımsızdır; olaylar (event) arka plan iş parçacığından tetiklenebilir,
/// bu yüzden form tarafında Invoke ile UI iş parçacığına geçilmelidir.
/// </summary>
public class ChatServerEngine
{
    private readonly List<ClientConnection> _clients = new();
    private readonly object _clientsLock = new();

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public bool IsRunning => _listener is not null;
    public int Port { get; private set; }

    /// <summary>Sunucu günlüğüne yazılacak bir olay olduğunda tetiklenir.</summary>
    public event EventHandler<string>? Log;

    /// <summary>Bağlı istemci listesi değiştiğinde tetiklenir.</summary>
    public event EventHandler? ClientsChanged;

    /// <summary>Kullanıcı adı almış (sohbete katılmış) istemcilerin anlık kopyası.</summary>
    public List<ClientConnection> GetClients()
    {
        lock (_clientsLock)
            return _clients.ToList();
    }

    /// <exception cref="SocketException">Port kullanımdaysa veya açılamazsa.</exception>
    public void Start(int port)
    {
        if (IsRunning)
            return;

        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start(); // Port doluysa SocketException fırlatır

        _listener = listener;
        _cts = new CancellationTokenSource();
        Port = port;
        OnLog($"Sunucu {port} portunda başlatıldı.");

        _ = AcceptLoopAsync(listener, _cts.Token);
    }

    public void Stop()
    {
        if (!IsRunning)
            return;

        _cts?.Cancel();
        _listener?.Stop();
        _listener = null;

        List<ClientConnection> toClose;
        lock (_clientsLock)
        {
            toClose = _clients.ToList();
            _clients.Clear();
        }
        foreach (var client in toClose)
            client.Dispose();

        ClientsChanged?.Invoke(this, EventArgs.Empty);
        OnLog("Sunucu durduruldu.");
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient tcpClient;
            try
            {
                tcpClient = await listener.AcceptTcpClientAsync(token);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                if (token.IsCancellationRequested) break;
                OnLog($"Bağlantı kabul hatası: {ex.Message}");
                continue;
            }

            var connection = new ClientConnection(tcpClient);
            OnLog($"Yeni bağlantı: {connection.RemoteEndPoint}");
            _ = HandleClientAsync(connection, token);
        }
    }

    /// <summary>Tek bir istemcinin yaşam döngüsü: katılma, mesajlaşma, ayrılma.</summary>
    private async Task HandleClientAsync(ClientConnection connection, CancellationToken token)
    {
        bool joined = false;
        try
        {
            joined = await TryJoinAsync(connection, token);
            if (!joined)
                return;

            while (!token.IsCancellationRequested)
            {
                ChatMessage? message = await connection.ReadMessageAsync(token);
                if (message is null || message.Type == MessageType.Leave)
                    break;

                await ProcessMessageAsync(connection, message);
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        finally
        {
            bool removed;
            lock (_clientsLock)
                removed = _clients.Remove(connection);
            connection.Dispose();

            if (removed)
            {
                OnLog($"{connection.Username} ayrıldı ({connection.RemoteEndPoint}).");
                ClientsChanged?.Invoke(this, EventArgs.Empty);
                if (!token.IsCancellationRequested)
                {
                    await BroadcastAsync(ChatMessage.SystemNotice($"{connection.Username} sohbetten ayrıldı."));
                    await BroadcastUserListAsync();
                }
            }
            else if (!joined)
            {
                OnLog($"Bağlantı kapandı: {connection.RemoteEndPoint}");
            }
        }
    }

    /// <summary>İlk mesajın Join olmasını bekler ve kullanıcı adını kontrol eder.</summary>
    private async Task<bool> TryJoinAsync(ClientConnection connection, CancellationToken token)
    {
        ChatMessage? join = await connection.ReadMessageAsync(token);
        if (join is null || join.Type != MessageType.Join)
        {
            await connection.SendAsync(ChatMessage.JoinRejected("Geçersiz bağlantı isteği."));
            return false;
        }

        string username = join.Sender.Trim();
        if (!Protocol.IsValidUsername(username, out string error))
        {
            await connection.SendAsync(ChatMessage.JoinRejected(error));
            return false;
        }

        bool added;
        lock (_clientsLock)
        {
            added = !_clients.Any(c => c.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
            if (added)
            {
                connection.Username = username;
                _clients.Add(connection);
            }
        }

        if (!added)
        {
            await connection.SendAsync(ChatMessage.JoinRejected($"'{username}' kullanıcı adı zaten kullanımda."));
            return false;
        }

        await connection.SendAsync(ChatMessage.JoinAccepted(username));
        OnLog($"{username} sohbete katıldı ({connection.RemoteEndPoint}).");
        ClientsChanged?.Invoke(this, EventArgs.Empty);

        await BroadcastAsync(ChatMessage.SystemNotice($"{username} sohbete katıldı."));
        await BroadcastUserListAsync();
        return true;
    }

    private async Task ProcessMessageAsync(ClientConnection sender, ChatMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.Text))
            return;

        string text = message.Text.Length > Protocol.MaxMessageLength
            ? message.Text[..Protocol.MaxMessageLength]
            : message.Text;

        switch (message.Type)
        {
            case MessageType.Chat:
                // Gönderen adı ve zaman sunucuda belirlenir (istemci taklit edemez)
                var chat = ChatMessage.Chat(sender.Username, text);
                OnLog(chat.ToDisplayString());
                await BroadcastAsync(chat);
                break;

            case MessageType.Private:
                await SendPrivateAsync(sender, message.Target, text);
                break;
        }
    }

    /// <summary>Özel mesajı yalnızca hedefe iletir, gönderene de bir kopyasını gönderir.</summary>
    private async Task SendPrivateAsync(ClientConnection sender, string? targetName, string text)
    {
        ClientConnection? target = GetClients().FirstOrDefault(c =>
            c.Username.Equals(targetName, StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            await TrySendAsync(sender, ChatMessage.SystemNotice($"'{targetName}' adlı kullanıcı bulunamadı."));
            return;
        }

        var privateMessage = ChatMessage.Private(sender.Username, target.Username, text);
        OnLog($"(Özel) {sender.Username} → {target.Username}");  // İçerik sunucu günlüğüne yazılmaz

        await TrySendAsync(target, privateMessage);
        if (target != sender)
            await TrySendAsync(sender, privateMessage);
    }

    /// <summary>Mesajı tüm bağlı istemcilere gönderir. Gönderilemeyen istemciler atlanır.</summary>
    private async Task BroadcastAsync(ChatMessage message)
    {
        foreach (var client in GetClients())
            await TrySendAsync(client, message);
    }

    private Task BroadcastUserListAsync()
    {
        var names = GetClients().Select(c => c.Username).OrderBy(n => n).ToList();
        return BroadcastAsync(ChatMessage.UserList(names));
    }

    private static async Task<bool> TrySendAsync(ClientConnection client, ChatMessage message)
    {
        try
        {
            await client.SendAsync(message);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            return false; // Bağlantısı kopmuş istemci; kendi okuma döngüsünde temizlenecek
        }
    }

    private void OnLog(string text) => Log?.Invoke(this, text);
}
