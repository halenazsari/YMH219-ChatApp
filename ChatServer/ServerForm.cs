using System.Net.Sockets;
using ChatApp.Shared;
using ChatServer.Network;

namespace ChatServer;

/// <summary>
/// Sunucu penceresi: sunucuyu başlatır/durdurur, bağlı istemcileri ve olay günlüğünü gösterir.
/// </summary>
public class ServerForm : Form
{
    private readonly ChatServerEngine _server = new();

    private readonly NumericUpDown _numPort = new();
    private readonly Button _btnStart = new();
    private readonly Button _btnStop = new();
    private readonly Label _lblStatus = new();
    private readonly ListView _lvClients = new();
    private readonly ListBox _lstLog = new();

    public ServerForm()
    {
        Text = "YMH219 - Chat Sunucusu";
        ClientSize = new Size(820, 520);
        MinimumSize = new Size(700, 400);
        StartPosition = FormStartPosition.CenterScreen;

        BuildLayout();

        // Sunucu olayları arka plan iş parçacığından gelir → UI iş parçacığına aktar
        _server.Log += (_, text) => RunOnUi(() => AddLog(text));
        _server.ClientsChanged += (_, _) => RunOnUi(RefreshClients);

        FormClosing += (_, _) => _server.Stop();
        UpdateUi();
    }

    private void BuildLayout()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 8, 8, 0), WrapContents = false };

        var lblPort = new Label { Text = "Port:", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
        _numPort.Minimum = 1024;
        _numPort.Maximum = 65535;
        _numPort.Value = Protocol.DefaultPort;
        _numPort.Width = 80;
        _numPort.Margin = new Padding(3, 5, 10, 3);

        _btnStart.Text = "▶ Sunucuyu Başlat";
        _btnStart.Size = new Size(140, 30);
        _btnStart.Click += BtnStart_Click;

        _btnStop.Text = "■ Durdur";
        _btnStop.Size = new Size(100, 30);
        _btnStop.Click += (_, _) => { _server.Stop(); UpdateUi(); };

        _lblStatus.AutoSize = false;
        _lblStatus.Size = new Size(260, 30);
        _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        _lblStatus.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _lblStatus.Margin = new Padding(12, 3, 3, 3);

        top.Controls.AddRange(new Control[] { lblPort, _numPort, _btnStart, _btnStop, _lblStatus });

        // Bağlı istemciler
        var grpClients = new GroupBox { Text = "Bağlı İstemciler", Dock = DockStyle.Left, Width = 380, Padding = new Padding(6) };
        _lvClients.Dock = DockStyle.Fill;
        _lvClients.View = View.Details;
        _lvClients.FullRowSelect = true;
        _lvClients.GridLines = true;
        _lvClients.Columns.Add("Kullanıcı", 110);
        _lvClients.Columns.Add("Adres (IP:Port)", 140);
        _lvClients.Columns.Add("Bağlanma", 100);
        grpClients.Controls.Add(_lvClients);

        // Günlük
        var grpLog = new GroupBox { Text = "Sunucu Günlüğü", Dock = DockStyle.Fill, Padding = new Padding(6) };
        _lstLog.Dock = DockStyle.Fill;
        _lstLog.IntegralHeight = false;
        _lstLog.Font = new Font("Consolas", 9);
        grpLog.Controls.Add(_lstLog);

        Controls.Add(grpLog);
        Controls.Add(grpClients);
        Controls.Add(top);
    }

    private void BtnStart_Click(object? sender, EventArgs e)
    {
        try
        {
            _server.Start((int)_numPort.Value);
        }
        catch (SocketException ex)
        {
            MessageBox.Show($"Sunucu başlatılamadı. Port kullanımda olabilir.\n\n{ex.Message}",
                "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        UpdateUi();
    }

    private void UpdateUi()
    {
        bool running = _server.IsRunning;
        _btnStart.Enabled = !running;
        _btnStop.Enabled = running;
        _numPort.Enabled = !running;
        _lblStatus.Text = running ? $"● Çalışıyor (port {_server.Port})" : "○ Durduruldu";
        _lblStatus.ForeColor = running ? Color.ForestGreen : Color.DimGray;
    }

    private void RefreshClients()
    {
        _lvClients.BeginUpdate();
        _lvClients.Items.Clear();
        foreach (var client in _server.GetClients())
        {
            var item = new ListViewItem(client.Username);
            item.SubItems.Add(client.RemoteEndPoint);
            item.SubItems.Add(client.ConnectedAt.ToString("HH:mm:ss"));
            _lvClients.Items.Add(item);
        }
        _lvClients.EndUpdate();
        Text = $"YMH219 - Chat Sunucusu ({_lvClients.Items.Count} istemci)";
    }

    private void AddLog(string text)
    {
        _lstLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {text}");
        _lstLog.TopIndex = _lstLog.Items.Count - 1;
    }

    /// <summary>Verilen işlemi UI iş parçacığında çalıştırır.</summary>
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
