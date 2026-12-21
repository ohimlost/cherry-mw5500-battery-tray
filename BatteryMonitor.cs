using System;
using System.Diagnostics;
using System.Threading;

namespace Mw5500
{
    public static class IconHandles
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError=true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr handle);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        public static extern bool SetProcessDPIAware();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int index);
    }
    public sealed class BatterySnapshot
    {
        public string Status { get; set; }
        public int? Percent { get; set; }
        public bool Charging { get; set; }
        public DateTime ReceivedUtc { get; set; }
        public string Raw { get; set; }
        public string Error { get; set; }
        public long Revision { get; set; }
        public int AgeSeconds { get; set; }
        public int? ReportedPercent { get; set; }
        public bool? ReportedCharging { get; set; }
        public int? LastStablePercent { get; set; }
        public DateTime LastStableUtc { get; set; }
        public string ConfirmationReason { get; set; }
        public int ConfirmationReports { get; set; }
        public string Source { get { return "CHERRY MW5500 receiver 046A:0133 / FF11 input 05 11"; } }
    }

    // State changes and freshness have one implementation shared by UI and regression tests.
    public sealed class BatteryState
    {
        public const int FreshSeconds = 90;
        private BatteryReading last;
        private string status = "Waiting";
        private string error;
        private long receivedMs;
        private long revision;
        private BatteryReading stable;
        private BatteryReading candidate;
        private int candidateReports;
        private long candidateStartedMs;
        private string confirmationReason;
        private const int JumpThreshold = 5;
        private const long ConfirmationMinimumMs = 2000;
        public void Accept(BatteryReading reading, long nowMs)
        {
            if (reading == null || !reading.Ok) { Invalidate("ReadError", "Invalid reading"); return; }
            BatteryReading checkedReading = null;
            try {
                string[] parts = reading.Raw.Split(' ');
                byte[] bytes = Array.ConvertAll(parts, p => Convert.ToByte(p, 16));
                checkedReading = HidBatteryReader.Parse(bytes);
            } catch { }
            if (checkedReading == null || checkedReading.Percent != reading.Percent ||
                checkedReading.Charging != reading.Charging || reading.ReceivedUtc == default(DateTime))
            { Invalidate("ReadError", "Report validation failed"); return; }
            // UI polling or a replay of one callback must never count as another
            // independent report or keep an old report fresh.
            if(last!=null && last.ReceivedUtc==reading.ReceivedUtc && last.Raw==reading.Raw)return;
            bool previousFresh=last!=null && nowMs>=receivedMs && nowMs-receivedMs<FreshSeconds*1000L;
            bool endedCharging=last!=null && last.Charging && !reading.Charging;
            if(!previousFresh)candidate=null;
            bool largeJump=stable!=null && Math.Abs(reading.Percent-stable.Percent)>=JumpThreshold;
            // Keep an owned snapshot so a reused report object cannot alter a validated reading.
            last = new BatteryReading { Ok=true,Percent=checkedReading.Percent,Charging=checkedReading.Charging,Raw=checkedReading.Raw,ReceivedUtc=reading.ReceivedUtc };
            receivedMs = nowMs;
            error = null;
            if(endedCharging) {
                BeginConfirmation(last,nowMs,UiText.T("充电状态已变化，等待连续新报告确认电量","Charging state changed; waiting for fresh reports"));
            } else if(candidate!=null) {
                if(last.Charging!=candidate.Charging || Math.Abs(last.Percent-candidate.Percent)>1 || nowMs<candidateStartedMs) {
                    BeginConfirmation(last,nowMs,confirmationReason);
                } else {
                    candidateReports++;
                    if(candidateReports>=2 && nowMs-candidateStartedMs>=ConfirmationMinimumMs)ConfirmLatest();
                }
            } else if(stable==null) {
                BeginConfirmation(last,nowMs,UiText.T("新连接的电量，等待连续新报告确认","New connection; waiting for fresh reports"));
            } else if(largeJump) {
                BeginConfirmation(last,nowMs,UiText.T("电量上报变化较大，等待连续新报告确认","Significant battery change; waiting for fresh reports"));
            } else ConfirmLatest();
            revision++;
        }
        private void BeginConfirmation(BatteryReading reading,long nowMs,string reason) {
            candidate=reading;candidateReports=1;candidateStartedMs=nowMs;
            confirmationReason=reason;status="Confirming";
        }
        private void ConfirmLatest() {
            // Show the actual latest report, never an average or a held 100%.
            stable=last;candidate=null;candidateReports=0;confirmationReason=null;status="Fresh";
        }
        public void Invalidate(string reason, string detail)
        {
            if(last==null && status==reason && error==detail)return;
            status = reason;
            error = detail;
            last = null;
            stable=null;candidate=null;candidateReports=0;confirmationReason=null;
            revision++;
        }
        public BatterySnapshot Snapshot(long nowMs)
        {
            int age = last == null ? 0 : (int)Math.Min(int.MaxValue, Math.Max(0, nowMs - receivedMs) / 1000);
            bool known = last != null && nowMs >= receivedMs;
            bool fresh = known && age < FreshSeconds;
            bool confirmed = fresh && status=="Fresh";
            return new BatterySnapshot {
                Status = known ? (fresh ? status : "Stale") : ((status=="Fresh" || status=="Confirming") ? "Stale" : status),
                Percent = confirmed ? (int?)last.Percent : null,
                Charging = fresh && last.Charging,
                ReceivedUtc = last == null ? default(DateTime) : last.ReceivedUtc,
                Raw = last == null ? null : last.Raw,
                AgeSeconds = age, Error = error, Revision = revision,
                ReportedPercent=last==null ? null : (int?)last.Percent,
                ReportedCharging=last==null ? null : (bool?)last.Charging,
                LastStablePercent=stable==null ? null : (int?)stable.Percent,
                LastStableUtc=stable==null ? default(DateTime) : stable.ReceivedUtc,
                ConfirmationReason=fresh ? confirmationReason : null,ConfirmationReports=fresh ? candidateReports : 0
            };
        }
    }

    public sealed class BatteryMonitor : IDisposable
    {
        private readonly object gate = new object();
        private readonly BatteryState state = new BatteryState();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Thread worker;
        private readonly object disposalGate = new object();
        private bool disposed;
        public BatteryMonitor()
        {
            worker = new Thread(Run) { IsBackground = true, Name = "MW5500 battery HID listener" };
            worker.Start();
        }
        private void Run()
        {
            while (!stop.WaitOne(0))
            {
                try {
                    HidBatteryReader.Listen(stop, reading => {
                        lock (gate) {
                            if (reading.Ok) state.Accept(reading, clock.ElapsedMilliseconds);
                            else state.Invalidate(reading.Error, null);
                        }
                    });
                }
                catch (Exception ex) {
                    lock (gate) state.Invalidate(ex.Message == "ReceiverMissing" || ex.Message == "MultipleReceivers"
                        ? ex.Message : "ReadError", ex.Message);
                }
                if (!stop.WaitOne(3000)) continue;
                break;
            }
        }
        public BatterySnapshot GetSnapshot()
        {
            lock (gate) return state.Snapshot(clock.ElapsedMilliseconds);
        }
        public bool HasStopped { get { return !worker.IsAlive; } }
        public void Dispose()
        {
            lock(disposalGate) {
                if(disposed)return;
                stop.Set();
                // A timed-out cancellation remains retryable; successful cleanup is idempotent.
                if(worker.Join(1500)){stop.Dispose();disposed=true;}
            }
        }
    }
}
