using System.Net.Sockets;
using ChatApp.Shared;
using ChatClient.Network;
using ChatClient.Services;

namespace ChatClient;

/// <summary>
/// İstemci penceresi: sunucuya kullanıcı adıyla bağlanır, mesaj gönderir ve alır.
/// </summary>
public class ClientForm : Form
{
    private readonly ChatClientConnection _connection = new();
    private readonly ChatHistory _history = new();

    // Bağlantı paneli
    private readonly TextBox _txtHost = new();
    private readonly NumericUpDown _numPort = new();
    private readonly TextBox _txtUsername = new();
    private readonly Button _btnConnect = new();
    private readonly Button _btnDisconnect = new();
    private readonly Label _lblStatus = new();

    // Sohbet alanı
    private readonly RichTextBox _rtbMessages = new();
    private readonly ListBox _lstUsers = new();
    private readonly ComboBox _cmbRecipient = new();
    private readonly TextBox _txtMessage = new();

    private const string Everyone = "Herkes";
    private readonly Button _btnSend = new();
    private readonly Button _btnSaveHistory = new();

    public ClientForm()
    {
        Text = "YMH219 - Chat İstemcisi";
        ClientSize = new Size(820, 560);
        MinimumSize = new Size(680, 420);
        StartPosition = FormStartPosition.CenterScreen;

        BuildLayout();

        _connection.MessageReceived += (_, msg) => RunOnUi(() => HandleMessage(msg));
        _connection.ConnectionLost += (_, reason) => RunOnUi(() => HandleConnectionLost(reason));

        FormClosing += async (_, _) => await _connection.DisconnectAsync();
        UpdateUi();
    }

    private void BuildLayout()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 8, 8, 0), WrapContents = false };

        _txtHost.Text = "127.0.0.1";
        _txtHost.Width = 110;
        _numPort.Minimum = 1024;
        _numPort.Maximum = 65535;
        _numPort.Value = Protocol.DefaultPort;
        _numPort.Width = 70;
        _txtUsername.Width = 120;
        _txtUsername.PlaceholderText = "Kullanıcı adı";
        _txtUsername.MaxLength = Protocol.MaxUsernameLength;

        _btnConnect.Text = "Bağlan";
        _btnConnect.Size = new Size(90, 28);
        _btnConnect.Click += BtnConnect_Click;

        _btnDisconnect.Text = "Bağlantıyı Kes";
        _btnDisconnect.Size = new Size(110, 28);
        _btnDisconnect.Click += BtnDisconnect_Click;

        _btnSaveHistory.Text = "Geçmişi Kaydet";
        _btnSaveHistory.Size = new Size(110, 28);
        _btnSaveHistory.Click += BtnSaveHistory_Click;

        _lblStatus.AutoSize = true;
        _lblStatus.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _lblStatus.Margin = new Padding(10, 7, 3, 3);

        top.Controls.AddRange(new Control[]
        {
            MakeLabel("Sunucu:"), _txtHost, MakeLabel("Port:"), _numPort,
            MakeLabel("Ad:"), _txtUsername, _btnConnect, _btnDisconnect, _btnSaveHistory, _lblStatus
        });

        // Sağda çevrimiçi kullanıcılar
        var grpUsers = new GroupBox { Text = "Çevrimiçi", Dock = DockStyle.Right, Width = 170, Padding = new Padding(6) };
        _lstUsers.Dock = DockStyle.Fill;
        _lstUsers.IntegralHeight = false;
        _lstUsers.DoubleClick += LstUsers_DoubleClick;
        var lblHint = new Label { Text = "Özel mesaj için çift tıklayın", Dock = DockStyle.Bottom, Height = 30, ForeColor = Color.Gray };
        grpUsers.Controls.Add(_lstUsers);
        grpUsers.Controls.Add(lblHint);

        // Altta mesaj yazma alanı
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(8, 6, 8, 6) };
        _btnSend.Text = "Gönder";
        _btnSend.Dock = DockStyle.Right;
        _btnSend.Width = 90;
        _btnSend.Click += async (_, _) => await SendCurrentMessageAsync();
        _txtMessage.Dock = DockStyle.Fill;
        _txtMessage.MaxLength = Protocol.MaxMessageLength;
        _txtMessage.PlaceholderText = "Mesajınızı yazın ve Enter'a basın...";
        _txtMessage.KeyDown += TxtMessage_KeyDown;
        _cmbRecipient.Dock = DockStyle.Left;
        _cmbRecipient.Width = 130;
        _cmbRecipient.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbRecipient.Items.Add(Everyone);
        _cmbRecipient.SelectedIndex = 0;
        bottom.Controls.Add(_txtMessage);
        bottom.Controls.Add(_cmbRecipient);
        bottom.Controls.Add(_btnSend);

        _rtbMessages.Dock = DockStyle.Fill;
        _rtbMessages.ReadOnly = true;
        _rtbMessages.BackColor = Color.White;
        _rtbMessages.Font = new Font("Segoe UI", 10);

        Controls.Add(_rtbMessages);
        Controls.Add(grpUsers);
        Controls.Add(bottom);
        Controls.Add(top);
    }

    private static Label MakeLabel(string text) =>
        new() { Text = text, AutoSize = true, Margin = new Padding(3, 7, 0, 3) };

    private async void BtnConnect_Click(object? sender, EventArgs e)
    {
        string username = _txtUsername.Text.Trim();
        if (!Protocol.IsValidUsername(username, out string error))
        {
            MessageBox.Show(error, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnConnect.Enabled = false;
        _lblStatus.Text = "Bağlanıyor...";
        _lblStatus.ForeColor = Color.DarkOrange;

        try
        {
            await _connection.ConnectAsync(_txtHost.Text.Trim(), (int)_numPort.Value, username);
            AppendLine($"[{DateTime.Now:HH:mm:ss}] *** {_txtHost.Text}:{_numPort.Value} sunucusuna '{username}' olarak bağlanıldı.", Color.Gray);
            _txtMessage.Focus();
        }
        catch (SocketException ex)
        {
            ShowError($"Sunucuya bağlanılamadı. Sunucunun çalıştığından ve adresin doğru olduğundan emin olun.\n\n{ex.Message}");
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or IOException or ArgumentException)
        {
            ShowError(ex.Message);
        }
        finally
        {
            UpdateUi();
        }
    }

    private async void BtnDisconnect_Click(object? sender, EventArgs e)
    {
        await _connection.DisconnectAsync();
        ResetUserList();
        AppendLine($"[{DateTime.Now:HH:mm:ss}] *** Bağlantı kesildi.", Color.Gray);
        UpdateUi();
    }

    private async void TxtMessage_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true; // "ding" sesini engelle
            await SendCurrentMessageAsync();
        }
    }

    private async Task SendCurrentMessageAsync()
    {
        string text = _txtMessage.Text.Trim();
        if (text.Length == 0 || !_connection.IsConnected)
            return;

        try
        {
            string recipient = _cmbRecipient.SelectedItem as string ?? Everyone;
            if (recipient == Everyone)
                await _connection.SendChatAsync(text);
            else
                await _connection.SendPrivateAsync(recipient, text);
            _txtMessage.Clear();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            ShowError($"Mesaj gönderilemedi: {ex.Message}");
            UpdateUi();
        }
    }

    private void HandleMessage(ChatMessage message)
    {
        switch (message.Type)
        {
            case MessageType.UserList:
                UpdateUserList(message.Users ?? new List<string>());
                break;

            case MessageType.Private:
                AppendLine(message.ToDisplayString(), Color.MediumVioletRed);
                break;

            case MessageType.Chat:
                bool mine = message.Sender == _connection.Username;
                AppendLine(message.ToDisplayString(), mine ? Color.RoyalBlue : Color.Black);
                break;

            case MessageType.System:
                AppendLine(message.ToDisplayString(), Color.Gray);
                break;
        }
    }

    /// <summary>Çevrimiçi listesini ve alıcı seçim kutusunu günceller.</summary>
    private void UpdateUserList(List<string> users)
    {
        _lstUsers.BeginUpdate();
        _lstUsers.Items.Clear();
        foreach (var user in users)
            _lstUsers.Items.Add(user == _connection.Username ? $"{user} (siz)" : user);
        _lstUsers.EndUpdate();

        // Seçili alıcı hâlâ çevrimiçiyse seçimi koru
        string? selected = _cmbRecipient.SelectedItem as string;
        _cmbRecipient.Items.Clear();
        _cmbRecipient.Items.Add(Everyone);
        foreach (var user in users.Where(u => u != _connection.Username))
            _cmbRecipient.Items.Add(user);
        _cmbRecipient.SelectedItem = selected is not null && _cmbRecipient.Items.Contains(selected) ? selected : Everyone;
    }

    private void LstUsers_DoubleClick(object? sender, EventArgs e)
    {
        if (_lstUsers.SelectedItem is not string item || item.EndsWith(" (siz)"))
            return;
        _cmbRecipient.SelectedItem = item;
        _txtMessage.Focus();
    }

    private void ResetUserList()
    {
        _lstUsers.Items.Clear();
        _cmbRecipient.Items.Clear();
        _cmbRecipient.Items.Add(Everyone);
        _cmbRecipient.SelectedIndex = 0;
    }

    private void HandleConnectionLost(string reason)
    {
        ResetUserList();
        AppendLine($"[{DateTime.Now:HH:mm:ss}] *** {reason}", Color.Firebrick);
        UpdateUi();
        ShowError(reason);
    }

    private void AppendLine(string text, Color color)
    {
        _history.AddLine(text);
        _rtbMessages.SelectionStart = _rtbMessages.TextLength;
        _rtbMessages.SelectionLength = 0;
        _rtbMessages.SelectionColor = color;
        _rtbMessages.AppendText(text + Environment.NewLine);
        _rtbMessages.ScrollToCaret();
    }

    private void BtnSaveHistory_Click(object? sender, EventArgs e)
    {
        if (_history.Count == 0)
        {
            MessageBox.Show("Kaydedilecek mesaj yok.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Mesaj Geçmişini Kaydet",
            Filter = "Metin dosyası (*.txt)|*.txt",
            FileName = ChatHistory.DefaultFileName(string.IsNullOrWhiteSpace(_txtUsername.Text) ? "istemci" : _txtUsername.Text.Trim())
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            _history.SaveToFile(dialog.FileName);
            MessageBox.Show($"{_history.Count} satır kaydedildi.", "Kaydedildi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Dosya kaydedilemedi:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void UpdateUi()
    {
        bool connected = _connection.IsConnected;
        _btnConnect.Enabled = !connected;
        _btnDisconnect.Enabled = connected;
        _txtHost.Enabled = _numPort.Enabled = _txtUsername.Enabled = !connected;
        _txtMessage.Enabled = _btnSend.Enabled = _cmbRecipient.Enabled = connected;
        _lblStatus.Text = connected ? $"● Bağlı: {_connection.Username}" : "○ Bağlı değil";
        _lblStatus.ForeColor = connected ? Color.ForestGreen : Color.DimGray;
    }

    private void ShowError(string text) =>
        MessageBox.Show(this, text, "Bağlantı Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);

    private void RunOnUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        if (InvokeRequired)
            BeginInvoke(action);
        else
            action();
    }
}
