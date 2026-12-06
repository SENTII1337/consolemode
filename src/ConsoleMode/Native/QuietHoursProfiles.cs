using System.Runtime.InteropServices;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>
/// Own-user Quiet Hours profile settings. This shell COM contract is used instead of the
/// restricted FocusSessionManager API and never edits the CloudStore binary representation.
/// Windows may remove the contract: callers must treat activation/read/write failures as unsupported.
/// </summary>
public sealed class QuietHoursProfiles : IFocusModeProfile
{
    private static readonly object Gate = new();
    private static readonly Guid ClassId = new("F53321FA-34F8-4B7F-B9A3-361877CB94CF");
    private const int ChangedApartment = unchecked((int)0x80010106);

    public string ReadProfile() => WithSettings(settings =>
    {
        settings.GetUserSelectedProfile(out var profile);
        return profile;
    });

    public void SetProfile(string profile)
    {
        if (!FocusModeProfiles.IsKnown(profile)) throw new ArgumentOutOfRangeException(nameof(profile));
        WithSettings(settings =>
        {
            settings.SetUserSelectedProfile(profile);
            return true;
        });
    }

    private static T WithSettings<T>(Func<IQuietHoursSettings, T> action)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134)) throw new PlatformNotSupportedException();
        lock (Gate)
        {
            var initialized = CoInitializeEx(0, 0 /* COINIT_MULTITHREADED */);
            if (initialized < 0 && initialized != ChangedApartment) Marshal.ThrowExceptionForHR(initialized);
            IQuietHoursSettings? settings = null;
            try
            {
                var clsid = ClassId;
                var iid = typeof(IQuietHoursSettings).GUID;
                Marshal.ThrowExceptionForHR(CoCreateInstance(ref clsid, 0, 4 /* CLSCTX_LOCAL_SERVER */, ref iid, out settings));
                return action(settings);
            }
            finally
            {
                if (settings is not null) Marshal.ReleaseComObject(settings);
                if (initialized >= 0) CoUninitialize();
            }
        }
    }

    [ComImport, Guid("6BFF4732-81EC-4FFB-AE67-B6C1BC29631F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IQuietHoursSettings
    {
        void GetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] out string profile);
        void SetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] string profile);
    }

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(nint reserved, uint flags);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoUninitialize();

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(ref Guid clsid, nint outer, uint context, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IQuietHoursSettings settings);
}
