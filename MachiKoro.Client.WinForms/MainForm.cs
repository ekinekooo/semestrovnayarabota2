using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MachiKoro.Common;

namespace MachiKoro.Client.WinForms;

public sealed class MainForm : Form
{
    private readonly MachiClientService _svc = new();
    private TextBox txtIp=null!, txtUser=null!, txtRoomId=null!;
    private NumericUpDown numPort=null!, numMaxPlayers=null!;
    private Button btnConnect=null!, btnCreate=null!, btnJoin=null!, btnReady=null!, btnRoll=null!, btnBuy=null!;
    private ComboBox cmbBuy=null!;
    private Label lblStatus=null!, lblTurn=null!, lblInfo=null!;
    private ListView lvPlayers=null!;
    private RichTextBox txtLog=null!;

    // Game over popup tekrar tekrar çıkmasın diye
    private string _lastGameOverInfo = "";

    public MainForm()
    {
        Text = "MachiKoroNet — WinForms Client";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(980, 620);
        Font = new Font("Segoe UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(18,18,20);
        BuildUi();
        Wire();
        SetConnected(false);
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Padding=new Padding(14)};
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,65));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,35));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,65));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,35));
        Controls.Add(root);

        var gbState=MakeGroup("Game State");
        root.Controls.Add(gbState,0,0);
        var stateLayout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};
        stateLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        stateLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        stateLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        gbState.Controls.Add(stateLayout);
        lblTurn=MakeLabel("Turn: -");
        lblInfo=MakeLabel("Info: -");
        stateLayout.Controls.Add(lblTurn,0,0);
        stateLayout.Controls.Add(lblInfo,0,1);
        lvPlayers=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,GridLines=true,
            BackColor=Color.FromArgb(26,26,30),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
        lvPlayers.Columns.Add("Player",140);
        lvPlayers.Columns.Add("Coins",70);
        lvPlayers.Columns.Add("Ready",70);
        lvPlayers.Columns.Add("Cards",360);
        stateLayout.Controls.Add(lvPlayers,0,2);

        var gbLog=MakeGroup("Log");
        root.Controls.Add(gbLog,0,1);
        txtLog=new RichTextBox{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Color.FromArgb(26,26,30),ForeColor=Color.Gainsboro,BorderStyle=BorderStyle.FixedSingle};
        gbLog.Controls.Add(txtLog);

        var right=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};
 right.RowStyles.Add(new RowStyle(SizeType.Absolute,210));
right.RowStyles.Add(new RowStyle(SizeType.Absolute,250));
right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        root.Controls.Add(right,1,0);
        root.SetRowSpan(right,2);

        var gbConn=MakeGroup("Connection");
        right.Controls.Add(gbConn,0,0);
        gbConn.Controls.Add(BuildConn());

        var gbLobby=MakeGroup("Lobby");
        right.Controls.Add(gbLobby,0,1);
        gbLobby.Controls.Add(BuildLobby());

        var gbGame=MakeGroup("Game Actions");
        right.Controls.Add(gbGame,0,2);
        gbGame.Controls.Add(BuildGame());
    }

    private sealed class CardOption
{
    public string Name { get; }
    public int Price { get; }

    public CardOption(string name, int price)
    {
        Name = name;
        Price = price;
    }

    public override string ToString() => $"{Name} (${Price})";
}

    private Control BuildConn()
    {
        var p=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(10)};
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        p.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
        p.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
        p.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
        p.RowStyles.Add(new RowStyle(SizeType.Absolute,56));
        p.Controls.Add(MakeLabel("IP:"),0,0);
        txtIp=MakeTextBox("127.0.0.1");
        p.Controls.Add(txtIp,1,0);
        p.Controls.Add(MakeLabel("Port:"),0,1);
        numPort=new NumericUpDown{Minimum=1,Maximum=65535,Value=5050,Dock=DockStyle.Fill};
        p.Controls.Add(numPort,1,1);
        p.Controls.Add(MakeLabel("User:"),0,2);
        var defaultUser = string.IsNullOrWhiteSpace(Environment.UserName) ? "player1" : Environment.UserName.Trim();
        txtUser=MakeTextBox(defaultUser);
        p.Controls.Add(txtUser,1,2);
        var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,130));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        btnConnect=MakeButton("Connect");
        lblStatus=MakeLabel("Status: Disconnected");
        lblStatus.ForeColor=Color.Silver;
        row.Controls.Add(btnConnect,0,0);
        row.Controls.Add(lblStatus,1,0);
        p.Controls.Add(row,0,3);
        p.SetColumnSpan(row,2);
        return p;
    }

    private Control BuildLobby()
{
    var p=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=5,Padding=new Padding(10)};
    p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
    p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));

    p.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
    p.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
    p.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
    p.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
    p.RowStyles.Add(new RowStyle(SizeType.Absolute,46));

    p.Controls.Add(MakeLabel("RoomId:"),0,0);
    txtRoomId=MakeTextBox("");
    p.Controls.Add(txtRoomId,1,0);

    p.Controls.Add(MakeLabel("Max:"),0,1);
    numMaxPlayers=new NumericUpDown{Minimum=2,Maximum=4,Value=4,Dock=DockStyle.Fill};
    p.Controls.Add(numMaxPlayers,1,1);

    btnCreate=MakeButton("Create Room");
    btnJoin=MakeButton("Join Room");
    btnReady=MakeButton("Ready");

    p.Controls.Add(btnCreate,0,2); p.SetColumnSpan(btnCreate,2);
    p.Controls.Add(btnJoin,0,3); p.SetColumnSpan(btnJoin,2);
    p.Controls.Add(btnReady,0,4); p.SetColumnSpan(btnReady,2);

    return p;
}

    private Control BuildGame()
    {
        var p=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(10)};
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        p.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        p.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
        p.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        p.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        btnRoll=MakeButton("Roll Dice");
        p.Controls.Add(btnRoll,0,0); p.SetColumnSpan(btnRoll,2);
        p.Controls.Add(MakeLabel("Buy:"),0,1);
        cmbBuy=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};

cmbBuy.Items.Add(new CardOption("Wheat Field", 1));
cmbBuy.Items.Add(new CardOption("Ranch", 1));
cmbBuy.Items.Add(new CardOption("Bakery", 1));
cmbBuy.Items.Add(new CardOption("Cafe", 2));
cmbBuy.Items.Add(new CardOption("Forest", 3));
cmbBuy.Items.Add(new CardOption("Convenience Store", 2));

cmbBuy.SelectedIndex=0;
        p.Controls.Add(cmbBuy,1,1);
        btnBuy=MakeButton("Buy Card");
        p.Controls.Add(btnBuy,0,2); p.SetColumnSpan(btnBuy,2);
        return p;
    }

    private void Wire()
    {
        btnConnect.Click += async (_,__) =>
        {
            try
            {
                if (!_svc.IsConnected)
                {
                    var user = string.IsNullOrWhiteSpace(txtUser.Text) ? "player1" : txtUser.Text.Trim();
                    await _svc.ConnectAsync(txtIp.Text.Trim(), (int)numPort.Value, user);
                    txtUser.Text = user;
                    _lastGameOverInfo = ""; // yeni bağlantıda sıfırla
                    SetConnected(true);
                }
                else
                {
                    await _svc.DisconnectAsync();
                    SetConnected(false);
                }
            }
            catch (Exception ex)
            {
                UiLog("[ERROR] " + ex.Message);
                SetConnected(false);
            }
        };

        btnCreate.Click += async (_,__) => { try { await _svc.CreateRoomAsync((int)numMaxPlayers.Value); } catch (Exception ex) { UiLog("[ERROR] " + ex.Message); } };
        btnJoin.Click += async (_,__) => { try { await _svc.JoinRoomAsync(txtRoomId.Text.Trim()); } catch (Exception ex) { UiLog("[ERROR] " + ex.Message); } };
        btnReady.Click += async (_,__) => { try { await _svc.ReadyAsync(true); } catch (Exception ex) { UiLog("[ERROR] " + ex.Message); } };
        btnRoll.Click += async (_,__) => { try { await _svc.RollAsync(); } catch (Exception ex) { UiLog("[ERROR] " + ex.Message); } };
        btnBuy.Click += async (_,__) =>
{
    try
    {
        var selected = cmbBuy.SelectedItem as CardOption;
        await _svc.BuyAsync(selected?.Name ?? "Wheat Field");
    }
    catch (Exception ex)
    {
        UiLog("[ERROR] " + ex.Message);
    }
};

        _svc.OnLog += msg => BeginInvokeSafe(() => UiLog("[LOG] " + msg));
        _svc.OnError += msg => BeginInvokeSafe(() => UiLog("[ERROR] " + msg));
        _svc.OnDisconnected += () => BeginInvokeSafe(() => SetConnected(false));
        _svc.OnRoomOk += ok => BeginInvokeSafe(() =>
        {
            txtRoomId.Text = ok.roomId;
            UiLog("[ROOM] roomId=" + ok.roomId);
            _lastGameOverInfo = ""; // yeni odada sıfırla
        });
        _svc.OnRollRes += rr => BeginInvokeSafe(() => UiLog("[ROLL] sum=" + rr.sum));

        _svc.OnState += st => BeginInvokeSafe(() =>
        {
            lblTurn.Text = "Turn: " + st.currentPlayer + " | lastRoll=" + st.lastRollSum;
            lblInfo.Text = "Info: " + st.info;
            RenderPlayers(st);

            var myTurn = string.Equals((st.currentPlayer ?? "").Trim(), (_svc.Username ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            btnRoll.Enabled = _svc.IsConnected && st.started && myTurn && st.lastRollSum == 0;
            btnBuy.Enabled = _svc.IsConnected && st.started && myTurn && st.lastRollSum > 0;

            
            if (!string.IsNullOrWhiteSpace(st.info) &&
                st.info.StartsWith("Game Over!", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(_lastGameOverInfo, st.info, StringComparison.Ordinal))
            {
                _lastGameOverInfo = st.info;
                UiLog("[GAME OVER] " + st.info);
                MessageBox.Show(this, st.info, "Game Result", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        });

        FormClosing += async (_,__) => { try { await _svc.DisconnectAsync(); } catch { } };
    }

    private void RenderPlayers(GameStateDto st)
    {
        lvPlayers.BeginUpdate();
        lvPlayers.Items.Clear();
        foreach (var p in st.players)
        {
            var cards = string.Join(", ", p.cards.Select(kv => kv.Key + "x" + kv.Value));
            var it = new ListViewItem(new[]{ p.name, p.coins.ToString(), p.ready ? "Yes" : "No", cards });
            lvPlayers.Items.Add(it);
        }
        lvPlayers.EndUpdate();
    }

    private void SetConnected(bool connected)
    {
        btnConnect.Text = connected ? "Disconnect" : "Connect";
        lblStatus.Text = connected ? "Status: Connected" : "Status: Disconnected";
        lblStatus.ForeColor = connected ? Color.LightGreen : Color.Silver;

        // Bağlandıktan sonra kimlik alanlarını kilitle 
        txtIp.Enabled = !connected;
        numPort.Enabled = !connected;
        txtUser.Enabled = !connected;

        btnCreate.Enabled = connected;
        btnJoin.Enabled = connected;
        btnReady.Enabled = connected;

        // Bunlar STATE geldiğinde sıraya göre açılacak
        btnRoll.Enabled = false;
        btnBuy.Enabled = false;
    }

    private void UiLog(string line)
    {
        txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + " " + line + "\n");
        txtLog.ScrollToCaret();
    }

    private GroupBox MakeGroup(string title) => new(){Text=title,Dock=DockStyle.Fill,ForeColor=Color.Gainsboro,BackColor=Color.FromArgb(18,18,20),Padding=new Padding(10)};
    private Label MakeLabel(string text) => new(){Text=text,Dock=DockStyle.Fill,ForeColor=Color.Gainsboro,TextAlign=ContentAlignment.MiddleLeft};
    private TextBox MakeTextBox(string text) => new(){Text=text,Dock=DockStyle.Fill,BackColor=Color.FromArgb(26,26,30),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
    private Button MakeButton(string text) => new(){Text=text,Dock=DockStyle.Fill,Height=42,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(40,40,46),ForeColor=Color.White};

    private void BeginInvokeSafe(Action a)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke((Delegate)a);
        else a();
    }
}
