using System.Runtime.InteropServices;
using Windows.Gaming.Input;

namespace Otium;

/// What the fingers do on a controller at this moment, whoever made it. The bits are those of Xbox; the triggers got the two that were free.
public readonly record struct Hand(int Down, double Roll)
{
    public const int Up = 1, Low = 2, Left = 4, Right = 8, Menu = 0x10, View = 0x20, LB = 0x100, RB = 0x200, LT = 0x400, RT = 0x800, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000, Ways = 15;
}

/// Reads every controller there is. Xbox ones, and whatever pretends to be one, through XInput; PlayStation, Switch and all others through Windows.Gaming.Input.
/// Two ways may show the same controller: a button is down when either says so, so nothing is ever pressed twice.
public static partial class Pads
{
    public enum Make { Xbox, Play, Switch }
    /// Whose signs the hints show: those of the controller that was touched last.
    public static Make Signs { get; private set; } = Make.Xbox;
#if DEBUG
    internal static void Pretend(Make m) => (Signs, played) = (m, true);
#endif
    /// One is connected.
    public static bool Here => seats != 0 || others.Count > 0 || played;

    static int seats; static long looked = -9999; static volatile bool stale = true, begun; static bool played; static List<Other> others = [];
    sealed class Other(RawGameController raw, Gamepad? pad)
    {
        public readonly RawGameController Raw = raw; public readonly Gamepad? Pad = pad; public readonly Make By = raw.HardwareVendorId switch { 0x054C => Make.Play, 0x057E => Make.Switch, _ => Make.Xbox };
        public readonly bool[] On = new bool[raw.ButtonCount]; public readonly GameControllerSwitchPosition[] Hats = new GameControllerSwitchPosition[raw.SwitchCount]; public readonly double[] Axes = new double[raw.AxisCount];
        public readonly int[] Map = [.. Enumerable.Range(0, raw.ButtonCount).Select(i => Bit(raw.HardwareVendorId, i))]; public int Tilt = -1;
    }

    /// Windows' own list takes a moment to wake up, so it is asked in the background, once the first screen stands.
    public static void Begin()
    {
        if (begun) return; begun = true;
        _ = Task.Run(() =>
        {
            try { RawGameController.RawGameControllerAdded += (_, _) => stale = true; RawGameController.RawGameControllerRemoved += (_, _) => stale = true; _ = RawGameController.RawGameControllers.Count; stale = true; Note("ok"); }
            catch (Exception e) { begun = false; Note(e.ToString()); }        // an edition of Windows without it: XInput still works
        });
    }
    /// A test copy writes down whether Windows gave its list: the packed app has no other way to say so.
    static void Note(string what) { if (Environment.GetEnvironmentVariable("OTIUM_QUIET") == "1") try { File.WriteAllText(Path.Combine(Place.Home, "pads.txt"), what); } catch (Exception) { } }
    static void List()
    {
        stale = false; var all = new List<Other>();
        try { foreach (var r in RawGameController.RawGameControllers) all.Add(new(r, Gamepad.FromGameController(r))); } catch (Exception) { }
        others = all;
    }

    /// Places without a controller are only looked at every two seconds: asking for one that is not there takes Windows a while.
    public static Hand Read()
    {
        int down = 0; double roll = 0; var now = Environment.TickCount64; var all = now - looked >= 2000; if (all) looked = now; if (begun && stale) List();
        for (var i = 0; i < 4; i++)
        {
            if (!all && (seats & 1 << i) == 0) continue;
            if (XInputGetState((uint)i, out var x) != 0) { seats &= ~(1 << i); continue; }
            seats |= 1 << i; var b = Known(x.Buttons, x.LX / 32767.0, x.LY / 32767.0, x.LT / 255.0, x.RT / 255.0); var r = Dead(x.RY / 32767.0); if (b != 0 || r != 0) Signs = Make.Xbox; down |= b; roll += r;
        }
        foreach (var o in others)
        {
            try
            {
                int b; double r;
                if (o.Pad is { } p) { var g = p.GetCurrentReading(); b = Known(Std(g.Buttons), g.LeftThumbstickX, g.LeftThumbstickY, g.LeftTrigger, g.RightTrigger); r = Dead(g.RightThumbstickY); }
                else { if (o.Raw.GetCurrentReading(o.On, o.Hats, o.Axes) == 0) continue; if (o.Tilt < 0) o.Tilt = Second(o.Axes); (b, r) = Raw(o.On, o.Map, o.Hats.Length > 0 ? (int)o.Hats[0] : 0, o.Axes, o.Tilt); }
                if (b != 0 || r != 0) Signs = o.By; down |= b; if (roll == 0) roll = r;
            }
            catch (Exception) { stale = true; }         // it was pulled out in this very moment
        }
        return new(down, Math.Clamp(roll, -1, 1));
    }

    /// The left stick counts as the four arrows, and a trigger as a button once it is pulled half way.
    static int Known(int buttons, double x, double y, double lt, double rt) => buttons & ~(Hand.LT | Hand.RT) | Lean(x, y) | (lt > 0.5 ? Hand.LT : 0) | (rt > 0.5 ? Hand.RT : 0);
    /// Only the stronger of the two directions: a stick is never held quite straight.
    internal static int Lean(double x, double y) => Math.Max(Math.Abs(x), Math.Abs(y)) < 0.55 ? 0 : Math.Abs(x) > Math.Abs(y) ? x > 0 ? Hand.Right : Hand.Left : y > 0 ? Hand.Up : Hand.Low;
    static double Dead(double y) => Math.Abs(y) < 0.2 ? 0 : (y - Math.Sign(y) * 0.2) / 0.8;
    static int Std(GamepadButtons b)
    {
        int Is(GamepadButtons one, int bit) => (b & one) != 0 ? bit : 0;
        return Is(GamepadButtons.DPadUp, Hand.Up) | Is(GamepadButtons.DPadDown, Hand.Low) | Is(GamepadButtons.DPadLeft, Hand.Left) | Is(GamepadButtons.DPadRight, Hand.Right) | Is(GamepadButtons.Menu, Hand.Menu) | Is(GamepadButtons.View, Hand.View)
            | Is(GamepadButtons.LeftShoulder, Hand.LB) | Is(GamepadButtons.RightShoulder, Hand.RB) | Is(GamepadButtons.A, Hand.A) | Is(GamepadButtons.B, Hand.B) | Is(GamepadButtons.X, Hand.X) | Is(GamepadButtons.Y, Hand.Y);
    }

    /// What button number i is, on a controller Windows knows only as "some controller". Sony counts square, cross, circle, triangle; Nintendo B, A, Y, X, and there A is the one that says yes; most others count like Xbox.
    internal static int Bit(int vendor, int i) => (vendor switch
    {
        0x054C => [Hand.X, Hand.A, Hand.B, Hand.Y, Hand.LB, Hand.RB, Hand.LT, Hand.RT, Hand.View, Hand.Menu],
        0x057E => [Hand.B, Hand.A, Hand.Y, Hand.X, Hand.LB, Hand.RB, Hand.LT, Hand.RT, Hand.View, Hand.Menu],
        _ => (int[])[Hand.A, Hand.B, Hand.X, Hand.Y, Hand.LB, Hand.RB, Hand.View, Hand.Menu]
    }).ElementAtOrDefault(i);
    /// Which axis is the right stick, up and down. Nobody says so: behind the left stick come its two axes and those of the triggers, in an order that differs. At rest a stick stands in the middle and a trigger at nothing.
    internal static int Second(double[] axes)
    {
        if (axes.Length < 4 || axes.Take(2).All(a => a == 0)) return axes.Length < 4 ? axes.Length : -1;           // nothing was read yet
        var mid = Enumerable.Range(2, axes.Length - 2).Where(i => Math.Abs(axes[i] - 0.5) < 0.2).ToList(); return mid.Count >= 2 ? mid[1] : axes.Length;
    }
    internal static (int Down, double Roll) Raw(bool[] on, int[] map, int hat, double[] axes, int tilt)
    {
        var b = 0; for (var i = 0; i < on.Length; i++) if (on[i]) b |= map[i];
        b |= hat switch { 1 => Hand.Up, 2 => Hand.Up | Hand.Right, 3 => Hand.Right, 4 => Hand.Low | Hand.Right, 5 => Hand.Low, 6 => Hand.Low | Hand.Left, 7 => Hand.Left, 8 => Hand.Up | Hand.Left, _ => 0 };
        if (axes.Length > 1 && (axes[0] != 0 || axes[1] != 0)) b |= Lean(axes[0] * 2 - 1, 1 - axes[1] * 2);            // here a stick goes from 0 to 1, and down is more
        return (b, tilt > 1 && tilt < axes.Length ? Dead(1 - axes[tilt] * 2) : 0);
    }

    [StructLayout(LayoutKind.Sequential)] struct State { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
    [LibraryImport("xinput1_4.dll")] private static partial uint XInputGetState(uint user, out State state);
}
