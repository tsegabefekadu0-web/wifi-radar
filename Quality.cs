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

    public static Quality Measure()
    {
        var result = new Quality();
        using (var ping = new Ping())
        {
            result.Idle(ping);
            result.Download = result.Transfer(ping, false);
            result.Upload = result.Transfer(ping, true);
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

    double Transfer(Ping ping, bool upload)
    {
        const int downSize = 400000, upSize = 130000;
        string endpoint = upload ? "__up" : "__down?bytes=" + downSize + "&x=" + Guid.NewGuid();
        string size = upload ? "size_upload" : "size_download";
        string args = "-q -s --max-time 6 --max-filesize 400000 -o NUL " +
            "-w \"%{http_code} %{" + size + "} %{time_total} %{time_starttransfer}\" " +
            (upload ? "--data-binary @- " : "") + "\"https://speed.cloudflare.com/" + endpoint + "\"";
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
                        input.Write(new byte[upSize], 0, upSize);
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
                string[] data = process.StandardOutput.ReadToEnd().Trim().Split(' ');
                double total, first;
                int transferred;
                bool timedOut = process.ExitCode == 28;
                if (data.Length != 4 || data[0] != "200" ||
                    !int.TryParse(data[1], out transferred) ||
                    !(process.ExitCode == 0 && transferred == (upload ? upSize : downSize) ||
                      timedOut && !upload && transferred >= 16384 && transferred <= downSize) ||
                    !double.TryParse(data[2], NumberStyles.Float, CultureInfo.InvariantCulture, out total) || total <= 0 ||
                    !double.TryParse(data[3], NumberStyles.Float, CultureInfo.InvariantCulture, out first)) return -1;
                if (!upload)
                    LoadedLatency = Median(loaded.Where(x => x.Item1 >= first * 1000 && x.Item1 + x.Item2 <= total * 1000)
                        .Select(x => x.Item2).ToList());
                if (!upload) PartialDownload = transferred < downSize;
                return transferred * 8 / (total * 1000000);
            }
        }
        catch (Win32Exception) { return -1; }
        catch (IOException) { return -1; }
        catch (InvalidOperationException) { return -1; }
    }

    string Suggest()
    {
        if (Download < 0 && Upload < 0) return "Speed test incomplete. Check sign-in or try again.";
        if (Loss >= 20) return "Several pings missed. Test another spot.";
        if (Latency < 0) return "No ping replies. Latency and loss unavailable.";
        if (LoadedLatency - Latency >= 80) return "Delay rises under load. Pause large transfers.";
        if (Jitter >= 35 || Latency >= 150) return "High delay. Try a different spot for calls.";
        if (Download < 0 || Upload < 0) return "One transfer failed. Retest to compare.";
        if (Loss > 0) return "A ping missed. Retest before a call.";
        if (Download < 2 || Upload < 1) return "Limited speed. Try lower video quality.";
        return "Steady replies during this short test.";
    }
}
