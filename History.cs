using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Radar
{
    void OpenHistory()
    {
        using (var dialog = new HistoryWindow(results.ToList(), current.name))
            dialog.ShowDialog(Visible||widget==null?(Form)this:widget);
    }

    sealed class HistoryWindow : Form
    {
        readonly ComboBox network = new ComboBox(), metric = new ComboBox();
        readonly DataGridView table = new DataGridView();
        readonly List<Result> history;
        List<Result> filtered;
        static readonly string[] metrics = { "Download", "Upload", "Latency", "Packet loss" };
        static readonly string[] units = { "Mbps", "Mbps", "ms", "%" };

        public HistoryWindow(List<Result> rows, string connected)
        {
            history = rows;
            Text = "Wi-Fi Radar  /  Test history";
            BackColor = bg;
            ForeColor = white;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(970, 620);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            Font = new Font("Segoe UI", 10);
            AddFilter(network, "Network", 453, 280);
            AddFilter(metric, "Metric", 750, 196);
            network.Items.Add("All networks");
            network.Items.AddRange(rows.Select(r => r.Network).Where(n => !string.IsNullOrEmpty(n)).Distinct().OrderBy(n => n).ToArray());
            metric.Items.AddRange(metrics);
            network.SelectedIndex = Math.Max(0, network.Items.IndexOf(connected ?? ""));
            metric.SelectedIndex = 0;
            network.SelectedIndexChanged += delegate { ReloadRows(); };
            metric.SelectedIndexChanged += delegate { Invalidate(); };
            table.SetBounds(24, 334, 922, 238);
            table.AccessibleName = "Test results, newest first";
            table.BackgroundColor = panel;
            table.GridColor = line;
            table.BorderStyle = BorderStyle.None;
            table.ReadOnly = true;
            table.AllowUserToAddRows = table.AllowUserToDeleteRows = false;
            table.RowHeadersVisible = table.AllowUserToResizeRows = table.AllowUserToResizeColumns = false;
            table.EnableHeadersVisualStyles = false;
            table.MultiSelect = false;
            table.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            table.ColumnHeadersHeight = 36;
            table.RowTemplate.Height = 33;
            table.DefaultCellStyle = new DataGridViewCellStyle {
                BackColor = panel, ForeColor = white, SelectionBackColor = Highlight,
                SelectionForeColor = white, Padding = new Padding(4,0,4,0)
            };
            table.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle {
                BackColor = line, ForeColor = soft, SelectionBackColor = line, SelectionForeColor = soft
            };
            string[] headers = { "Date and time", "Network", "AP", "Spot", "Down Mbps", "Up Mbps", "Ping ms", "Loss %" };
            int[] widths = { 162, 172, 76, 126, 110, 95, 84, 75 };
            for (int i = 0; i < headers.Length; i++)
            {
                int col = table.Columns.Add("col"+i, headers[i]);
                table.Columns[col].Width = widths[i];
                table.Columns[col].SortMode = DataGridViewColumnSortMode.NotSortable;
                if (i >= 4) table.Columns[col].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            Controls.Add(table);
            Pixels.Apply(this);
            table.ColumnHeadersHeight=Pixels.Px(36);
            table.RowTemplate.Height=Pixels.Px(33);
            for(int i=0;i<widths.Length;i++)table.Columns[i].Width=Pixels.Px(widths[i]);
            ReloadRows();
        }

        void AddFilter(ComboBox filter, string name, int left, int width)
        {
            filter.SetBounds(left, 32, width, 32);
            filter.AccessibleName = name;
            filter.BackColor = panel;
            filter.ForeColor = white;
            filter.FlatStyle = FlatStyle.Flat;
            filter.DropDownStyle = ComboBoxStyle.DropDownList;
            Controls.Add(filter);
        }

        static double Reading(Result row, int index)
        {
            var q = row.Data;
            return index == 0 ? q.Download : index == 1 ? q.Upload : index == 2 ? q.Latency : q.Loss;
        }

        static bool Known(double value)
        {
            return value >= 0 && !double.IsInfinity(value);
        }

        static string Number(Result row, int index)
        {
            double v = Reading(row, index);
            return Known(v) ? v.ToString(index < 2 ? "0.00" : "0.#") + (index == 0 && row.Data.PartialDownload ? "*" : "") : "-";
        }

        void ReloadRows()
        {
            filtered = history.Where(r => network.SelectedIndex == 0 || r.Network == (string)network.SelectedItem)
                              .OrderByDescending(r => r.When).ToList();
            table.Rows.Clear();
            foreach (var row in filtered)
            {
                string ap = row.AccessPoint ?? "";
                table.Rows.Add(row.When.ToString("yyyy-MM-dd HH:mm"), row.Network,
                    ap.Length == 0 ? "-" : ap.Substring(Math.Max(0, ap.Length - 5)),
                    string.IsNullOrWhiteSpace(row.Spot) ? "-" : row.Spot,
                    Number(row,0), Number(row,1), Number(row,2), Number(row,3));
            }
            table.ClearSelection();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; Pixels.Begin(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Txt(g, "Test history", 24, 15, 410, 27, white, true);
            Txt(g, "Network", 453, 6, 250, 13, soft);
            Txt(g, "Metric", 750, 6, 185, 13, soft);
            Card(g, 24, 79, 922, 211);
            Txt(g, "Latest tests   /   " + filtered.Count, 25, 297, 600, 17, white, true);
            Txt(g, "AP shows the last two address pairs.   /   -  Unavailable     *  Partial download", 24, 581, 915, 14, soft);
            int index = metric.SelectedIndex;
            var known = filtered.Where(r => Known(Reading(r,index))).ToList();
            Txt(g, metrics[index] + "   /   " + units[index], 45, 91, 380, 17, white, true);
            if (known.Count == 0)
            {
                Txt(g, filtered.Count == 0 ? "Run Test internet on Home to start your history." :
                    "No readings for this metric. Choose another metric or network.", 46, 169, 850, 17, soft);
                return;
            }
            Txt(g, "Latest reading    " + Number(known[0], index) + " " + units[index], 669, 91, 260, 16, mint, true);
            double max = index == 3 ? 100 : Math.Max(0.01, known.Max(r => Reading(r,index)));
            long first = filtered.Last().When.Ticks, span = filtered.First().When.Ticks - first;
            for (int j = 0; j <= 2; ++j)
            {
                int y = 138 + j * 53;
                Txt(g, (max * (2-j)/2).ToString("0.##"), 45, y-12, 68, 13, soft);
                Fill(g, line, 120, y, 792, 1);
            }
            Point? previous = null;
            using (var pen = new Pen(mint, 2))
            for (int i = filtered.Count-1; i >= 0; --i)
            {
                var row = filtered[i];
                double value = Reading(row,index);
                if (!Known(value)) { previous = null; continue; }
                int x = span == 0 ? 516 : 120 + (int)(792.0 * (row.When.Ticks-first) / span);
                var point = new Point(x, 244 - (int)Math.Round(value/max*106));
                if (previous.HasValue && previous.Value != point) g.DrawLine(pen, previous.Value, point);
                Dot(g, mint, x, point.Y, 4);
                previous = point;
            }
            Txt(g, filtered.Last().When.ToString("MMM d HH:mm"), 119, 253, 170, 13, soft);
            if (span > 0) Txt(g, filtered.First().When.ToString("MMM d HH:mm"), 813, 253, 125, 13, soft);
            if (known.Count == 1) Txt(g,"One reading. Run another test for a trend.", 382, 253, 340, 13, soft);
        }
    }
}
