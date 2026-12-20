using System.Runtime.InteropServices;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>
/// Windows Core Audio (MMDevice API) for the output devices: list, switch the default, enable a
/// disabled one, volume and mute (issue #91).
/// Switching the default output uses IPolicyConfig, which Windows doesn't document but has kept
/// stable since Windows 7; the Control Panel, EarTrumpet and AudioSwitcher use it.
/// </summary>
internal static class CoreAudio
{
    private const int ERender = 0;
    private const int EConsole = 0, EMultimedia = 1, ECommunications = 2;
    private const int DeviceStateActive = 0x1, DeviceStateDisabled = 0x2, DeviceStateUnplugged = 0x8;
    private const int StgmRead = 0;
    private const int ClsctxAll = 0x17;
    private const ushort VtLpwstr = 31;

    // PKEY_Device_DeviceDesc: the endpoint's own name ("Speakers", "LG TV").
    private static readonly PropertyKey DeviceDescKey = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 2);
    // PKEY_DeviceInterface_FriendlyName: the adapter ("Realtek(R) Audio", "NVIDIA High Definition Audio").
    private static readonly PropertyKey InterfaceFriendlyNameKey = new(new Guid("026e516e-b814-414b-83cd-856d6fef4822"), 2);

    /// <summary>Quick settings only needs one live output. Leave names,
    /// defaults and property stores to the picker when it actually opens.</summary>
    internal static bool HasActiveOutput()
    {
        var enumerator = CreateEnumerator();
        try
        {
            var collection = enumerator.EnumAudioEndpoints(ERender, DeviceStateActive);
            try
            {
                var count = collection.GetCount();
                for (var i = 0; i < count; i++)
                {
                    var device = collection.Item(i);
                    try { if (device.GetState() == DeviceStateActive) return true; }
                    finally { Release(device); }
                }
                return false;
            }
            finally { Release(collection); }
        }
        finally { Release(enumerator); }
    }

    /// <summary>Only the settings page and full snapshots need disabled and unplugged outputs.</summary>
    public static AudioInventory ReadInventory(bool includeAllRoles, bool activeOnly = false)
    {
        var result = new List<AudioEndpoint>();
        var enumerator = CreateEnumerator();
        try
        {
            var defaults = includeAllRoles ? ReadDefaults(enumerator)
                : new AudioDefaults(TryGetDefaultId(enumerator, EConsole), null, null);
            var states = activeOnly ? DeviceStateActive : DeviceStateActive | DeviceStateDisabled | DeviceStateUnplugged;
            var collection = enumerator.EnumAudioEndpoints(ERender, states);
            try
            {
                var count = collection.GetCount();
                for (var i = 0; i < count; i++)
                {
                    var device = collection.Item(i);
                    try
                    {
                        var state = device.GetState();
                        // It may have been unplugged between enumeration and this read.
                        if (activeOnly && state != DeviceStateActive) continue;
                        result.Add(ReadEndpoint(device, state == DeviceStateActive));
                    }
                    finally { Release(device); }
                }
            }
            finally { Release(collection); }
            return new AudioInventory(defaults, result);
        }
        finally { Release(enumerator); }
    }

    private static AudioEndpoint ReadEndpoint(IMMDevice device, bool active)
    {
        var store = device.OpenPropertyStore(StgmRead);
        try
        {
            return new AudioEndpoint(device.GetId(), GetString(store, DeviceDescKey),
                GetString(store, InterfaceFriendlyNameKey), active);
        }
        finally { Release(store); }
    }

    private static AudioDefaults ReadDefaults(IMMDeviceEnumerator enumerator) => new(
        TryGetDefaultId(enumerator, EConsole), TryGetDefaultId(enumerator, EMultimedia),
        TryGetDefaultId(enumerator, ECommunications));

    public static AudioDefaults ReadDefaults()
    {
        var enumerator = CreateEnumerator();
        try { return ReadDefaults(enumerator); }
        finally { Release(enumerator); }
    }

    public static void SetDefaults(AudioDefaults targets)
    {
        var enumerator = CreateEnumerator();
        IPolicyConfig? policy = null;
        try
        {
            targets.Apply(() => ReadDefaults(enumerator), (role, id) =>
            {
                policy ??= CreatePolicyConfig();
                Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, role));
            });
        }
        finally
        {
            Release(policy);
            Release(enumerator);
        }
    }

    /// <summary>Enables an output disabled in Sound settings.</summary>
    public static void Enable(string endpointId)
    {
        var policy = CreatePolicyConfig();
        try { Marshal.ThrowExceptionForHR(policy.SetEndpointVisibility(endpointId, 1)); }
        finally { Release(policy); }
    }

    /// <summary>Read the name, ID, volume and mute from the same default endpoint.
    /// Opening the menu should not enumerate the other outputs or reopen this one by ID.</summary>
    public static (string? Name, string? Endpoint, int Percent, bool Muted) ReadDefaultVolume()
    {
        var enumerator = CreateEnumerator();
        try
        {
            IMMDevice device;
            try { device = enumerator.GetDefaultAudioEndpoint(ERender, EConsole); }
            catch (COMException ex) when (ex.HResult == unchecked((int)0x80070490))
            {
                return (null, null, -1, false);
            }
            try
            {
                var endpoint = ReadEndpoint(device, active: true);
                var name = AudioNaming.DisplayName(endpoint.Name, endpoint.AdapterName);
                try
                {
                    return WithVolume(device, v => (name, endpoint.Id,
                        (int)Math.Round(v.GetMasterVolumeLevelScalar() * 100), v.GetMute()));
                }
                catch (COMException ex)
                {
                    AppLog.Write($"Áudio: controle do volume indisponível ({ex.HResult:X})");
                    return (name, null, -1, false);
                }
            }
            finally { Release(device); }
        }
        finally { Release(enumerator); }
    }

    public static void WriteVolume(VolumeChange change) =>
        WithVolume(change.Endpoint, v =>
        {
            var context = Guid.Empty;
            if (change.Percent is { } percent)
                v.SetMasterVolumeLevelScalar(Math.Clamp(percent, 0, 100) / 100f, ref context);
            v.SetMute(change.Muted, ref context);
            return 0;
        });

    private static T WithVolume<T>(string endpointId, Func<IAudioEndpointVolume, T> action)
    {
        var enumerator = CreateEnumerator();
        try
        {
            var device = enumerator.GetDevice(endpointId);
            try { return WithVolume(device, action); }
            finally { Release(device); }
        }
        finally { Release(enumerator); }
    }

    private static T WithVolume<T>(IMMDevice device, Func<IAudioEndpointVolume, T> action)
    {
        var iid = typeof(IAudioEndpointVolume).GUID;
        var volume = (IAudioEndpointVolume)device.Activate(ref iid, ClsctxAll, IntPtr.Zero);
        try { return action(volume); }
        finally { Release(volume); }
    }

    private static string? TryGetDefaultId(IMMDeviceEnumerator enumerator, int role)
    {
        try
        {
            var device = enumerator.GetDefaultAudioEndpoint(ERender, role);
            try { return device.GetId(); }
            finally { Release(device); }
        }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80070490)) // E_NOTFOUND
        {
            return null; // no output at all
        }
    }

    private static string GetString(IPropertyStore store, PropertyKey key)
    {
        var value = default(PropVariant);
        try
        {
            store.GetValue(ref key, out value);
            return value.Type == VtLpwstr && value.Pointer != IntPtr.Zero ? Marshal.PtrToStringUni(value.Pointer) ?? "" : "";
        }
        finally { PropVariantClear(ref value); }
    }

    private static IMMDeviceEnumerator CreateEnumerator() => (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();

    private static IPolicyConfig CreatePolicyConfig() => (IPolicyConfig)new PolicyConfigClientCom();

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject)) Marshal.ReleaseComObject(comObject);
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey(Guid formatId, int propertyId)
    {
        public Guid FormatId = formatId;
        public int PropertyId = propertyId;
    }

    /// <summary>Just enough of PROPVARIANT to read strings (24 bytes on 64-bit, 16 on 32-bit).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Pointer;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorCom { }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfigClientCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        IMMDeviceCollection EnumAudioEndpoints(int dataFlow, int stateMask);
        IMMDevice GetDefaultAudioEndpoint(int dataFlow, int role);
        IMMDevice GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id);
        void RegisterEndpointNotificationCallback(IntPtr client);
        void UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        int GetCount();
        IMMDevice Item(int index);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object Activate(ref Guid iid, int clsCtx, IntPtr activationParams);
        IPropertyStore OpenPropertyStore(int access);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetId();
        int GetState();
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        int GetCount();
        PropertyKey GetAt(int index);
        void GetValue(ref PropertyKey key, out PropVariant value);
        void SetValue(ref PropertyKey key, ref PropVariant value);
        void Commit();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr notify);
        void UnregisterControlChangeNotify(IntPtr notify);
        uint GetChannelCount();
        void SetMasterVolumeLevel(float levelDb, ref Guid eventContext);
        void SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
        float GetMasterVolumeLevel();
        float GetMasterVolumeLevelScalar();
        void SetChannelVolumeLevel(uint channel, float levelDb, ref Guid eventContext);
        void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid eventContext);
        float GetChannelVolumeLevel(uint channel);
        float GetChannelVolumeLevelScalar(uint channel);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
        [return: MarshalAs(UnmanagedType.Bool)]
        bool GetMute();
    }

    /// <summary>
    /// Only the last two methods are called; the ones before them hold their place in the vtable,
    /// so their parameters don't matter.
    /// </summary>
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
        [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
        [PreserveSig] int ResetDeviceFormat(IntPtr a);
        [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
        [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int visible);
    }
}
