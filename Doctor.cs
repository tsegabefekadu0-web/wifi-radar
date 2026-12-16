using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Radar
{
    void OpenDoctor()
    {
        using (var dialog = new NetworkDoctor(this)) dialog.ShowDialog(Visible||widget==null?(Form)this:widget);
    }

    sealed class NetworkDoctor : Form
    {
        const int Attempts = 8;
        readonly Radar app;
        readonly Label network, message, recommendation;
        readonly Label[] targets = new Label[3], results = new Label[3];
        readonly Button retry = new Button();
        static readonly IPAddress cloudflare = IPAddress.Parse("1.1.1.1"), google = IPAddress.Parse("8.8.8.8");

        internal NetworkDoctor(Radar owner)
        {
            app = owner;
            Text = "Network Doctor";
            ClientSize = new Size(640, 475);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AddText("Network Doctor", 24, 16, 360, 38, 24, white, true);
            network = AddText("", 26, 58, 590, 24, 15, soft, false);
            retry.SetBounds(473, 16, 141, 42);
            retry.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            retry.FlatStyle = FlatStyle.Flat;
            retry.FlatAppearance.BorderSize = 0;
            retry.Cursor = Cursors.Hand;
            retry.BackColor = mint;
            retry.ForeColor = bg;
            Controls.Add(retry);
            for (int i = 0; i < 3; i++)
            {
                int y = 94 + i * 57;
                targets[i] = AddText("", 24, y, 282, 54, 15, white, true);
                results[i] = AddText("", 306, y, 310, 54, 15, soft, false);
                targets[i].BackColor = results[i].BackColor = panel;
                targets[i].Padding = results[i].Padding = new Padding(14, 0, 14, 0);
                results[i].TextAlign = ContentAlignment.MiddleRight;
            }
            targets[1].Text = "Cloudflare    /    1.1.1.1";
            targets[2].Text = "Google    /    8.8.8.8";
            message = AddText("", 26, 275, 590, 35, 19, mint, true);
            recommendation = AddText("", 26, 311, 590, 63, 16, white, false);
            AddText("Eight pings per address. Times show the median reply. A router or network can block pings even when websites work.", 26, 384, 586, 64, 14, soft, false);
            Pixels.Apply(this);
            Shown += delegate { Run(); };
            retry.Click += delegate { Run(); };
        }

        Label AddText(string text, int x, int y, int w, int h, int size, Color color, bool bold)
        {
            var label = new Label { Text = text, ForeColor = color, UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel) };
            label.SetBounds(x, y, w, h);
            Controls.Add(label);
            return label;
        }

        [DllImport("iphlpapi.dll")]
        static extern int GetBestInterface(uint address, out int index);

        sealed class Route
        {
            public Guid Adapter;
            public string Network, Bssid;
            public IPAddress Gateway;
            public int Index;

            public bool UsesWifi(IPAddress destination)
            {
                int index;
                return destination != null && GetBestInterface(BitConverter.ToUInt32(destination.GetAddressBytes(), 0), out index) == 0 && index == Index;
            }

            public static Route Current()
            {
                Guid id;
                Signal signal;
                bool disconnected;
                if (!TryNative(out id, out signal, out disconnected))
                {
                    string raw = Read("interfaces");
                    if (!Guid.TryParse(Field(raw, "GUID"), out id)) return null;
                    signal = Parse(raw, Field(raw, "SSID"));
                }
                if (signal == null || signal.level < 0) return null;
                var card = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n =>
                    n.OperationalStatus == OperationalStatus.Up && n.Id.Equals(id.ToString("B"), StringComparison.OrdinalIgnoreCase));
                if (card == null || !card.Supports(NetworkInterfaceComponent.IPv4)) return null;
                var properties = card.GetIPProperties();
                return new Route { Adapter = id, Network = signal.name, Bssid = signal.id,
                    Index = properties.GetIPv4Properties().Index,
                    Gateway = properties.GatewayAddresses.Select(g => g.Address).FirstOrDefault(a =>
                        a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any)) };
            }

            public bool Matches(Route end)
            {
                return end != null && Adapter == end.Adapter && Network == end.Network &&
                    Bssid == end.Bssid && Equals(Gateway, end.Gateway) && Index == end.Index;

            }
        }

        sealed class Replies
        {
            public int Count;
            public double Median;
            public string Note;
            public bool Uneven { get { return Count > 0 && (Count <= Attempts - 2 || Median > 150); } }

            public static Replies Measure(Route route, IPAddress address)
            {
                if (address == null) return new Replies { Note = "No IPv4 gateway" };
                if (!route.UsesWifi(address)) return new Replies { Note = "Outside Wi-Fi route" };
                var times = new List<long>();
                using (var ping = new Ping())
                {
                    for (int i = 0; i < Attempts; i++)
                    {
                        try
                        {
                            var reply = ping.Send(address, 800);
                            if (reply.Status == IPStatus.Success) times.Add(reply.RoundtripTime);
                        }
                        catch (PingException) { return new Replies { Note = "Ping unavailable" }; }
                        if (i < Attempts - 1) System.Threading.Thread.Sleep(350);
                    }
                }
                if (!route.UsesWifi(address)) return new Replies { Note = "Route changed" };
                if (times.Count == 0) return new Replies { Note = "No replies" };
                times.Sort();
                return new Replies { Count = times.Count, Median = (times[times.Count / 2] + times[(times.Count - 1) / 2]) / 2.0 };
            }
        }

        enum WebCheck { Reachable, SignInPossible, Unknown }

        static WebCheck CheckWeb()
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("http://www.msftconnecttest.com/connecttest.txt");
                request.AllowAutoRedirect = false;
                request.Timeout = request.ReadWriteTimeout = 4000;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    if (response.StatusCode != HttpStatusCode.OK) return WebCheck.SignInPossible;
                    var buf = new char[64];
                    return new string(buf, 0, reader.ReadBlock(buf, 0, buf.Length)).Trim() == "Microsoft Connect Test"
                        ? WebCheck.Reachable : WebCheck.SignInPossible;
                }
            }
            catch (WebException) { return WebCheck.Unknown; }
            catch (IOException) { return WebCheck.Unknown; }
        }

        void Explain(Replies[] rows, WebCheck web, int signal)
        {
            var local = rows[0];
            var remote = rows.Skip(1).Where(r => r.Count > 0).ToList();
            if (web == WebCheck.SignInPossible)
                Tell("A sign-in page may be waiting", "The web check returned an unexpected page. Open Smart Connect and choose Open sign-in.");
            else if (remote.Count == 0 && web == WebCheck.Reachable)
                Tell("The web check worked", "Internet ping results are unavailable. Use Test internet on Home to measure download speed.");
            else if (remote.Count == 0)
                Tell("Internet access is unconfirmed", "Check for a sign-in page in Smart Connect, then try a website. Network rules can also block these checks.");
            else if (local.Uneven && remote.Any(r => r.Uneven))
                Tell("Local and internet replies varied", "Try another spot with a stronger signal, then run this check again.");
            else if (remote.Count == 2 && remote.All(r => r.Uneven))
                Tell("Both internet checks were uneven", "Pause large transfers and retest. If delays continue, compare a different network.");
            else if (remote.Any(r => r.Uneven))
                Tell("Internet replies varied", "One destination responded slowly or missed requests. Try again before switching networks.");
            else if (web == WebCheck.Unknown)
                Tell("Pings worked, but the web check failed", "Try opening a website. A sign-in requirement or a DNS problem may be affecting browsing.");
            else if (signal < 45)
                Tell("Your signal is weak", "Internet replies look good now. Use Find Spot to look for stronger coverage.");
            else
                Tell("Internet replies look good", "The web check worked. If a specific app still feels slow, compare its performance with Test internet on Home.");
        }

        void Tell(string headline, string advice)
        {
            message.Text = headline;
            recommendation.Text = advice;
        }

        async void Run()
        {
            retry.Enabled = false;
            retry.Text = "Checking...";
            int version = app.connectionVersion;
            string name = app.current.name;
            int signal = app.current.level;
            network.Text = signal < 0 ? "Waiting for Wi-Fi" : name + "    /    Signal " + signal + "%";
            targets[0].Text = "Wi-Fi gateway";
            foreach (var label in results) { label.Text = "Checking..."; label.ForeColor = soft; }
            Tell("Checking your connection", "Testing the local gateway, two internet addresses and a Microsoft web page.");
            try
            {
                var route = await Task.Run(() => Route.Current());
                if (IsDisposed) return;
                if (route == null || signal < 0 || route.Network != name)
                {
                    Tell("No active IPv4 Wi-Fi connection", "Connect to Wi-Fi and run this check again.");
                    return;
                }
                if (route.Gateway != null) targets[0].Text += "    /    " + route.Gateway;
                var web = Task.Run(() => CheckWeb());
                var rows = await Task.WhenAll(new[] { route.Gateway, cloudflare, google }.Select(address => Task.Run(() => Replies.Measure(route, address))));
                var check = await web;
                var end = await Task.Run(() => Route.Current());
                if (IsDisposed) return;
                if (app.connectionVersion != version || !route.Matches(end) || rows.Any(r => r.Note == "Route changed"))
                {
                    Tell("Wi-Fi changed during the check", "Stay in one spot and retry to get comparable readings.");
                    return;
                }
                for (int i = 0; i < rows.Length; i++)
                {
                    var row = rows[i];
                    results[i].Text = row.Note ?? (row.Count + "/8 replies    /    " + row.Median.ToString("0.#") + " ms");
                    results[i].ForeColor = row.Count == Attempts ? mint : soft;
                }
                Explain(rows, check, signal);
            }
            catch (Exception)
            {
                if (!IsDisposed) Tell("Check unavailable", "Check Windows Wi-Fi access and try again.");
            }
            finally
            {
                if (!IsDisposed)
                {
                    foreach (var label in results) if (label.Text == "Checking...") label.Text = "Unavailable";
                    retry.Text = "Try again";
                    retry.Enabled = true;
                }
            }
        }
    }
}

