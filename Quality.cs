using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;

internal sealed class Quality
{
    public double Download = -1, Upload = -1, Latency = -1, Jitter = -1, LoadedLatency = -1, Loss = -1;
    public string Advice;
    public bool PartialDownload;

    internal sealed class Reading
    {
        internal int Phase;
        internal double Down = -1, Up = -1;
        internal bool Estimated;
    }
    public static Quality Measure(IProgress<Reading> progress = null)
    {
        var result = new Quality();
        using (var ping = new Ping())
        {
            result.Idle(ping);
            // Reserve part of the same payload budget for short, provisional
            // samples. Never mix adapter traffic or preview rates into history.
            var preview = new Quality();
            if (progress != null) {
                progress.Report(new Reading { Phase=1 });
                double down = preview.Transfer(ping, false, 250000, 3);
                progress.Report(new Reading { Phase=1, Down=down });
            }
            result.Download = result.Transfer(ping, false, progress==null ? DownSize : DownSize-250000);
            if (progress != null) {
                progress.Report(new Reading { Phase=2, Down=result.Download, Estimated=result.PartialDownload });
                double up = preview.Transfer(ping, true, 125000, 3);
                progress.Report(new Reading { Phase=2, Down=result.Download, Up=up, Estimated=result.PartialDownload });
            }
            result.Upload = result.Transfer(ping, true, progress==null ? UpSize : UpSize-125000);
        }
        result.Advice = result.Suggest();
        return result;
    }

    static long Sample(Ping ping)
    {
        try
        {
            var reply = ping.Send(IPAddress.Parse("1.1.1.1"), 550);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : -1;
        }
        catch (PingException) { return -1; }
        catch (InvalidOperationException) { return -1; }
    }

    static double Median(List<long> times)
    {
        if (times.Count == 0) return -1;
        times.Sort();
        return (times[times.Count / 2] + times[(times.Count - 1) / 2]) / 2.0;
    }

    void Idle(Ping ping)
    {
        const int count = 10;
        var times = new List<long>();
        var differences = new List<long>();
        long previous = -1;
        for (int i = 0; i < count; i++)
        {
            var clock = Stopwatch.StartNew();
            long ms = Sample(ping);
            if (ms >= 0)
            {
                times.Add(ms);
                if (previous >= 0) differences.Add(Math.Abs(ms - previous));
            }
            previous = ms;
            if (i < count - 1) Thread.Sleep(Math.Max(0, 350 - (int)clock.ElapsedMilliseconds));
        }
        if (times.Count == 0) return;
        Loss = 100.0 * (count - times.Count) / count;
        Latency = Median(times);
        if (differences.Count > 0) Jitter = differences.Average();
    }

    const int DownSize = 4000000, UpSize = 1000000, Streams = 2;

    // Parallel requests start together. Count bytes over their shared response
    // window, including any slower tail, without adding per-stream rates.
    internal double Rate(string output, bool upload, out double first, out double end, int size=0)
    {
        first = double.MaxValue;
        end = 0;
        int bytes = 0;
        foreach (string line in output.Split(new[] {'\r','\n'}, StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split(' ');
            int n;
            double total, start;
            int expected = size>0 ? size : upload ? UpSize : DownSize;
            if (fields.Length != 5 || fields[0] != "200" ||
                !int.TryParse(fields[1], out n) || n < 16384 || n > expected ||
                !(fields[4] == "0" && n == expected || !upload && fields[4] == "28") ||
                !double.TryParse(fields[2], NumberStyles.Float, CultureInfo.InvariantCulture, out total) ||
                !double.TryParse(fields[3], NumberStyles.Float, CultureInfo.InvariantCulture, out start) ||
                !(start > 0 && total > start && total < 10)) continue;
            bytes += n;
            first = Math.Min(first, start);
            end = Math.Max(end, total);
        }
        if (bytes == 0 || end - first < 0.01) return -1;
        if (!upload) PartialDownload = bytes < Streams * (size>0 ? size : DownSize);
        return bytes * 8.0 / ((end - first) * 1000000);
    }

    double Transfer(Ping ping, bool upload, int size, int seconds=6)
    {
        string endpoint = upload ? "__up" : "__down?bytes=" + size + "&x=[1-" + Streams + "]" + Guid.NewGuid();
        string format = upload ? "%{size_upload} %{time_total} %{time_pretransfer}" :
                                 "%{size_download} %{time_total} %{time_starttransfer}";
        string args = "-q -s --max-time " + seconds + " --max-filesize " + size + " -o NUL " +
            "-w \"%{http_code} " + format + " %{exitcode}\\n\" " +
            (upload ? "--data-binary @- " : "--parallel --parallel-immediate ") +
            "\"https://speed.cloudflare.com/" + endpoint + "\"";
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "curl.exe"), args)
        {
            CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardInput = upload
        };
        try
        {
            using (var process = Process.Start(start))
            {
                var loaded = new List<Tuple<long,long>>();
                var clock = Stopwatch.StartNew();
                if (upload)
                {
                    using (var input = process.StandardInput.BaseStream)
                        input.Write(new byte[size], 0, size);
                }
                else
                {
                    while (!process.WaitForExit(320) && clock.ElapsedMilliseconds < 6000)
                    {
                        long at = clock.ElapsedMilliseconds;
                        long ms = Sample(ping);
                        if (ms >= 0 && !process.HasExited) loaded.Add(Tuple.Create(at, ms));
                    }
                }
                if (!process.WaitForExit(Math.Max(0, 6800 - (int)clock.ElapsedMilliseconds)))
                {
                    process.Kill();
                    return -1;
                }
                double first, total;
                double rate = Rate(process.StandardOutput.ReadToEnd(), upload, out first, out total, size);
                if (!upload && rate >= 0)
                    LoadedLatency = Median(loaded.Where(x => x.Item1 >= first * 1000 && x.Item1 + x.Item2 <= total * 1000)
                        .Select(x => x.Item2).ToList());
                return rate;
            }
        }
        catch (Win32Exception) { return -1; }
        catch (IOException) { return -1; }
        catch (InvalidOperationException) { return -1; }
    }

    string Suggest()
    {
        if (Download < 0 && Upload < 0) return "Speed test incomplete. Check sign-in or try again.";
        if (Upload < 0) return "Upload failed. Retest to measure upload.";
        if (Download < 0) return "Download failed. Retest to measure download.";
        if (Loss >= 20) return "Several pings missed. Test another spot.";
        if (Latency < 0) return "No ping replies. Latency and loss unavailable.";
        if (LoadedLatency - Latency >= 80) return "Delay rises under load. Pause large transfers.";
        if (Jitter >= 35 || Latency >= 150) return "High delay. Try a different spot for calls.";
        if (Loss > 0) return "A ping missed. Retest before a call.";
        if (Download < 2 || Upload < 1) return "Limited speed. Try lower video quality.";
        return "Steady replies during this short test.";
    }
}
