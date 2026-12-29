// Tests of the port's image helpers, built and run by tests/test_port_cs.py.
using System;
using System.Reflection;
using System.Threading;
using Wish.Core;

public static class PortTests
{
    private static int s_failed;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
        if (!ok) s_failed++;
    }

    public static int Main()
    {
        Thumbnail();
        Sizes();
        MainThread();
        return s_failed;
    }

    // A phone portrait as the game handles it: 480x640 RGBA in one fixed buffer.
    private static void Thumbnail()
    {
        var img = new byte[480 * 640 * 4];
        for (int y = 0; y < 640; y++)
            for (int x = 0; x < 480; x++)
            {
                int o = (y * 480 + x) * 4;
                img[o] = (byte)(x * 255 / 479); img[o + 1] = (byte)(y * 255 / 639); img[o + 2] = 7; img[o + 3] = 255;
            }
        Check(NativeImageUtil.Crop(img, 4, 480, 640, 0, 80, 480, 480) == 0 && img[1] == 80 * 255 / 639, "crop keeps the wanted rows");
        Check(NativeImageUtil.Rescale(img, 480, 480, 50, 50) == 0, "rescale of an image smaller than its buffer");
        int last = (49 * 50 + 49) * 4;
        Check(img[0] < 6 && img[last] > 249 && img[1] < 40 && img[last + 1] > 215, "orientation is kept");
        Check(img[last + 2] == 7 && img[last + 3] == 255, "blue and alpha are kept");
    }

    private static void Sizes()
    {
        var img = new byte[4 * 4 * 4];
        img[0] = 9;
        Check(NativeImageUtil.Rescale(img, 1, 1, 4, 4) == 0 && img[60] == 9, "enlarge");
        Check(NativeImageUtil.Rescale(img, 5, 4, 2, 2) < 0, "source larger than the buffer");
        Check(NativeImageUtil.Rescale(img, 2, 2, 5, 4) < 0, "result larger than the buffer");
        Check(NativeImageUtil.Crop(img, 4, 4, 4, uint.MaxValue, 0, 2, 2) < 0, "crop offset overflows");
        Check(NativeImageUtil.Crop(null, 4, 4, 4, 0, 0, 2, 2) < 0, "no image");
    }

    // Runs work on another thread; returns its result, or -1 when the call threw (which ends the game's worker thread).
    private static int OnWorker(Func<string> work, bool pump, out string result)
    {
        string r = "unset"; bool threw = false;
        var t = new Thread(() => { try { r = PortMainThread.Run(work); } catch (Exception) { threw = true; } });
        t.Start();
        while (pump && t.IsAlive) { PortMainThread.Drain(); Thread.Sleep(1); }
        t.Join();
        result = r;
        return threw ? -1 : 0;
    }

    private static void MainThread()
    {
        typeof(PortMainThread).GetMethod("Init", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        string r;
        Check(OnWorker(() => "x", true, out r) == 0 && r == "x", "work runs on the main thread");
        Check(OnWorker(() => { throw new InvalidOperationException(); }, true, out r) == 0 && r == null, "an exception does not reach the worker");
        PortMainThread.TimeoutMs = 50;
        bool ran = false;
        Check(OnWorker(() => { ran = true; return "late"; }, false, out r) == 0 && r == null, "a timeout does not reach the worker");
        try { PortMainThread.Drain(); Check(!ran, "abandoned work is not run later"); }
        catch (Exception e) { Check(false, "abandoned work breaks the main thread: " + e.GetType().Name); }
        Check(OnWorker(() => { Thread.Sleep(200); return "slow"; }, true, out r) == 0 && r == "slow", "started work is finished after the timeout");
    }
}
