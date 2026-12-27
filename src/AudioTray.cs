using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace AudioTray
{
    internal enum EDataFlow
    {
        ERender = 0,
        ECapture = 1,
        EAll = 2
    }

    internal enum ERole
    {
        EConsole = 0,
        EMultimedia = 1,
        ECommunications = 2
    }

    [Flags]
    internal enum DeviceState
    {
        Active = 0x00000001,
        Disabled = 0x00000002,
        NotPresent = 0x00000004,
        Unplugged = 0x00000008,
        All = 0x0000000F
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyKey
    {
        public Guid fmtid;
        public int pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropVariant
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public IntPtr p;
        public int p2;
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(EDataFlow dataFlow, DeviceState dwStateMask, out IMMDeviceCollection ppDevices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);

        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);

        [PreserveSig]
        int RegisterEndpointNotificationCallback(IntPtr pClient);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [ComImport]
    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        [PreserveSig]
        int GetCount(out uint pcDevices);

        [PreserveSig]
        int Item(uint nDevice, out IMMDevice ppDevice);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);

        [PreserveSig]
        int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);

        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);

        [PreserveSig]
        int GetState(out DeviceState pdwState);
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig]
        int GetCount(out uint cProps);

        [PreserveSig]
        int GetAt(uint iProp, out PropertyKey pkey);

        [PreserveSig]
        int GetValue(ref PropertyKey key, out PropVariant pv);

        [PreserveSig]
        int SetValue(ref PropertyKey key, ref PropVariant propvar);

        [PreserveSig]
        int Commit();
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr pNotify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr pNotify);
        [PreserveSig] int GetChannelCount(out uint pnChannelCount);
        [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
        [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        [PreserveSig] int SetMute(bool bMute, ref Guid pguidEventContext);
        [PreserveSig] int GetMute(out bool pbMute);
        [PreserveSig] int GetVolumeStepInfo(out uint pnStep, out uint pnStepCount);
        [PreserveSig] int VolumeStepUp(ref Guid pguidEventContext);
        [PreserveSig] int VolumeStepDown(ref Guid pguidEventContext);
        [PreserveSig] int QueryHardwareSupport(out uint pdwHardwareSupportMask);
        [PreserveSig] int GetVolumeRange(out float pflVolumeMindB, out float pflVolumeMaxdB, out float pflVolumeIncrementdB);
    }

    [ComImport]
    [Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat();
        [PreserveSig] int GetDeviceFormat();
        [PreserveSig] int ResetDeviceFormat();
        [PreserveSig] int SetDeviceFormat();
        [PreserveSig] int GetProcessingPeriod();
        [PreserveSig] int SetProcessingPeriod();
        [PreserveSig] int GetShareMode();
        [PreserveSig] int SetShareMode();
        [PreserveSig] int GetPropertyValue();
        [PreserveSig] int SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, ERole role);
        [PreserveSig] int SetEndpointVisibility();
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumerator
    {
    }

    [ComImport]
    [Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    internal class PolicyConfigClient
    {
    }

    internal sealed class AudioDevice
    {
        public string Id;
        public string Name;
    }

    internal static class AudioManager
    {
        private const int ClsctxAll = 23;

        private static PropertyKey friendlyNameKey = new PropertyKey
        {
            fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
            pid = 14
        };

        public static List<AudioDevice> GetRenderDevices()
        {
            return GetDevices(EDataFlow.ERender);
        }

        internal static List<AudioDevice> GetDevices(EDataFlow flow)
        {
            IMMDeviceCollection collection;
            var enumerator = Enumerator();
            try
            {
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(flow, DeviceState.Active, out collection));
            }
            finally
            {
                Release(enumerator);
            }

            uint count;
            Marshal.ThrowExceptionForHR(collection.GetCount(out count));

            var devices = new List<AudioDevice>();
            for (uint i = 0; i < count; i++)
            {
                IMMDevice device = null;
                try
                {
                    Marshal.ThrowExceptionForHR(collection.Item(i, out device));
                    string id;
                    Marshal.ThrowExceptionForHR(device.GetId(out id));
                    devices.Add(new AudioDevice { Id = id, Name = GetFriendlyName(device) });
                }
                finally
                {
                    Release(device);
                }
            }

            Release(collection);
            return devices;
        }

        public static string GetDefaultRenderDeviceId()
        {
            return GetDefaultDeviceId(EDataFlow.ERender);
        }

        internal static string GetDefaultDeviceId(EDataFlow flow)
        {
            const int NotFound = unchecked((int)0x80070490);
            var enumerator = Enumerator();
            IMMDevice device = null;
            try
            {
                var result = enumerator.GetDefaultAudioEndpoint(flow, ERole.EMultimedia, out device);
                if (result == NotFound) return null;
                Marshal.ThrowExceptionForHR(result);
                string id;
                Marshal.ThrowExceptionForHR(device.GetId(out id));
                return id;
            }
            finally
            {
                Release(device);
                Release(enumerator);
            }
        }

        public static void SetDefaultRenderDevice(string deviceId)
        {
            var config = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                Marshal.ThrowExceptionForHR(config.SetDefaultEndpoint(deviceId, ERole.EConsole));
                Marshal.ThrowExceptionForHR(config.SetDefaultEndpoint(deviceId, ERole.EMultimedia));
                Marshal.ThrowExceptionForHR(config.SetDefaultEndpoint(deviceId, ERole.ECommunications));
            }
            finally
            {
                Release(config);
            }
        }

        public static float GetDefaultRenderVolume()
        {
            IMMDevice device = null;
            object endpoint = null;
            try
            {
                Marshal.ThrowExceptionForHR(Enumerator().GetDefaultAudioEndpoint(EDataFlow.ERender, ERole.EMultimedia, out device));
                var iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out endpoint));
                var volume = (IAudioEndpointVolume)endpoint;
                float scalar;
                Marshal.ThrowExceptionForHR(volume.GetMasterVolumeLevelScalar(out scalar));
                return scalar;
            }
            finally
            {
                Release(endpoint);
                Release(device);
            }
        }

        public static bool GetDefaultRenderMute()
        {
            IMMDevice device = null;
            object endpoint = null;
            try
            {
                Marshal.ThrowExceptionForHR(Enumerator().GetDefaultAudioEndpoint(EDataFlow.ERender, ERole.EMultimedia, out device));
                var iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out endpoint));
                var volume = (IAudioEndpointVolume)endpoint;
                bool muted;
                Marshal.ThrowExceptionForHR(volume.GetMute(out muted));
                return muted;
            }
            finally
            {
                Release(endpoint);
                Release(device);
            }
        }

        private static IMMDeviceEnumerator Enumerator()
        {
            return (IMMDeviceEnumerator)new MMDeviceEnumerator();
        }

        internal static string GetFriendlyName(IMMDevice device)
        {
            IPropertyStore store = null;
            try
            {
                Marshal.ThrowExceptionForHR(device.OpenPropertyStore(0, out store));
                PropVariant value;
                Marshal.ThrowExceptionForHR(store.GetValue(ref friendlyNameKey, out value));
                try
                {
                    var name = Marshal.PtrToStringUni(value.p);
                    return string.IsNullOrWhiteSpace(name) ? "Unknown audio device" : name;
                }
                finally
                {
                    PropVariantClear(ref value);
                }
            }
            finally
            {
                Release(store);
            }
        }

        internal static void Release(object item)
        {
            if (item != null && Marshal.IsComObject(item))
            {
                Marshal.ReleaseComObject(item);
            }
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant pvar);
    }

    [XmlRoot("AudioTrayConfig")]
    public sealed class AppConfig
    {
        public string CommandName { get; set; }
        public uint HotkeyModifiers { get; set; }
        public uint HotkeyKey { get; set; }
        public uint InputHotkeyModifiers { get; set; }
        public uint InputHotkeyKey { get; set; }
        public bool DarkMode { get; set; }
        public ThemeMode? Theme { get; set; }
        public List<string> CycleDeviceIds { get; set; }
        public List<DeviceSelection> CycleDevices { get; set; }
        public List<string> InputCycleDeviceIds { get; set; }
        public List<string> HiddenMixerAppIds { get; set; }
        public List<DeviceMark> Marks { get; set; }

        public AppConfig()
        {
            CommandName = "Default command";
            HotkeyModifiers = HotkeyWindow.ModAlt | HotkeyWindow.ModControl;
            HotkeyKey = HotkeyWindow.VkA;
            InputHotkeyModifiers = HotkeyWindow.ModAlt | HotkeyWindow.ModShift;
            InputHotkeyKey = (uint)Keys.D;
            DarkMode = true;
            CycleDeviceIds = new List<string>();
            CycleDevices = new List<DeviceSelection>();
            InputCycleDeviceIds = new List<string>();
            HiddenMixerAppIds = new List<string>();
            Marks = new List<DeviceMark>();
        }
    }

    public sealed class DeviceSelection
    {
        [XmlAttribute]
        public string DeviceId { get; set; }

        [XmlAttribute]
        public string DeviceName { get; set; }
    }

    public sealed class DeviceMark
    {
        [XmlAttribute]
        public string DeviceId { get; set; }

        [XmlAttribute]
        public string DeviceName { get; set; }

        [XmlAttribute]
        public string ColorName { get; set; }
    }

    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WmHotkey = 0x0312;
        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModShift = 0x0004;
        public const uint ModWin = 0x0008;
        public const uint VkA = 0x41;
        private const int HotkeyId = 9142;
        public bool Registered { get; private set; }
        private uint currentModifiers, currentKey;

        public event EventHandler HotkeyPressed;

        public HotkeyWindow(uint modifiers, uint key)
        {
            CreateHandle(new CreateParams());
            Register(modifiers, key);
        }

        public bool Register(uint modifiers, uint key)
        {
            if (Registered && currentModifiers == modifiers && currentKey == key) return true;
            var restore = Registered;
            if (Registered)
            {
                UnregisterHotKey(Handle, HotkeyId);
                Registered = false;
            }

            if (RegisterHotKey(Handle, HotkeyId, modifiers, key))
            {
                Registered = true;
                currentModifiers = modifiers;
                currentKey = key;
                return true;
            }

            if (restore) Registered = RegisterHotKey(Handle, HotkeyId, currentModifiers, currentKey);
            return false;
        }

        public void Dispose()
        {
            if (Registered)
            {
                UnregisterHotKey(Handle, HotkeyId);
            }

            DestroyHandle();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId && HotkeyPressed != null)
            {
                HotkeyPressed(this, EventArgs.Empty);
            }

            base.WndProc(ref m);
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }

    internal sealed class TrayAppContext : ApplicationContext
    {
        private readonly string configPath;
        private readonly NotifyIcon notifyIcon;
        private readonly Timer timer;
        private readonly HotkeyWindow hotkeyWindow;
        private readonly HotkeyWindow inputHotkeyWindow;
        private readonly Dictionary<string, Color> knownColors;
        private readonly AppConfig config;

        private List<AudioDevice> devices;
        private string currentDeviceId;
        private SettingsForm settingsForm;
        private TrayFlyoutWindow trayPanel;
        private bool darkMode;
        private Icon currentIcon;
        private Bitmap currentBitmap;
        private IntPtr currentIconHandle;
        private string currentIconKey;

        public TrayAppContext()
        {
            configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "audiotray.config.xml");
            knownColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
            {
                { "Blue", Color.FromArgb(59, 130, 246) },
                { "Cyan", Color.FromArgb(6, 182, 212) },
                { "Teal", Color.FromArgb(20, 184, 166) },
                { "Green", Color.FromArgb(34, 197, 94) },
                { "Yellow", Color.FromArgb(234, 179, 8) },
                { "Orange", Color.FromArgb(249, 115, 22) },
                { "Red", Color.FromArgb(239, 68, 68) },
                { "Pink", Color.FromArgb(236, 72, 153) },
                { "Purple", Color.FromArgb(168, 85, 247) },
                { "Slate", Color.FromArgb(148, 163, 184) }
            };

            config = LoadConfig(configPath);
            darkMode = ThemePreference.IsDark(SelectedTheme);
            devices = new List<AudioDevice>();

            notifyIcon = new NotifyIcon { Icon = AppIcon.Load(), Visible = true };
            hotkeyWindow = new HotkeyWindow(config.HotkeyModifiers, config.HotkeyKey);
            hotkeyWindow.HotkeyPressed += delegate { SwitchNextDevice(); };
            inputHotkeyWindow = new HotkeyWindow(config.InputHotkeyModifiers, config.InputHotkeyKey);
            inputHotkeyWindow.HotkeyPressed += delegate { SwitchNextInputDevice(); };

            timer = new Timer { Interval = 1000 };
            timer.Tick += delegate { RefreshTick(); };
            timer.Start();
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            RefreshDevices();
            RebuildMenu();
            UpdateTrayIcon();
            notifyIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowTrayPanel(Cursor.Position);
            };
            ScheduleFlyoutWarmup();
        }

        private void ScheduleFlyoutWarmup()
        {
            var warmup = new Timer { Interval = 400 };
            warmup.Tick += delegate
            {
                warmup.Stop();
                warmup.Dispose();
                if (trayPanel == null)
                {
                    try
                    {
                        trayPanel = new TrayFlyoutWindow(this);
                        trayPanel.WarmUp();
                    }
                    catch { }
                }
            };
            warmup.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                timer.Stop();
                timer.Dispose();
                hotkeyWindow.Dispose();
                inputHotkeyWindow.Dispose();
                if (settingsForm != null)
                {
                    settingsForm.Dispose();
                    settingsForm = null;
                }
                if (trayPanel != null)
                {
                    trayPanel.Close();
                    trayPanel = null;
                }

                if (notifyIcon.ContextMenuStrip != null)
                {
                    notifyIcon.ContextMenuStrip.Dispose();
                }

                notifyIcon.Visible = false;
                DisposeIconState();
                notifyIcon.Dispose();
            }

            base.Dispose(disposing);
        }

        private static AppConfig LoadConfig(string path)
        {
            if (!File.Exists(path))
            {
                return new AppConfig { Theme = ThemeMode.System };
            }

            try
            {
                using (var stream = File.OpenRead(path))
                {
                    return NormalizeConfig((AppConfig)new XmlSerializer(typeof(AppConfig)).Deserialize(stream));
                }
            }
            catch
            {
                return new AppConfig();
            }
        }

        private static AppConfig NormalizeConfig(AppConfig loaded)
        {
            var normalized = loaded ?? new AppConfig();
            if (normalized.CycleDeviceIds == null)
            {
                normalized.CycleDeviceIds = new List<string>();
            }

            if (normalized.CycleDevices == null)
            {
                normalized.CycleDevices = new List<DeviceSelection>();
            }

            normalized.CycleDevices = normalized.CycleDevices
                .Where(selection => selection != null &&
                    (!string.IsNullOrWhiteSpace(selection.DeviceId) || !string.IsNullOrWhiteSpace(selection.DeviceName)))
                .ToList();

            normalized.CycleDeviceIds = normalized.CycleDeviceIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            normalized.InputCycleDeviceIds = (normalized.InputCycleDeviceIds ?? new List<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            normalized.HiddenMixerAppIds = (normalized.HiddenMixerAppIds ?? new List<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (normalized.Marks == null)
            {
                normalized.Marks = new List<DeviceMark>();
            }

            return normalized;
        }

        private void SaveConfig()
        {
            using (var stream = File.Create(configPath))
            {
                new XmlSerializer(typeof(AppConfig)).Serialize(stream, config);
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume) return;
            currentIconKey = null;
            try { RefreshAll(); }
            catch { }
        }

        private void RefreshTick()
        {
            try { ApplyCurrentTheme(); }
            catch { }

            var oldId = currentDeviceId;
            var oldDevices = devices;
            try
            {
                RefreshDevices();
            }
            catch
            {
                SetNotifyText("AudioTray: \u65e0\u6cd5\u8bfb\u53d6\u97f3\u9891\u8bbe\u5907");
                return;
            }

            try
            {
                if (!oldDevices.Select(device => device.Id).SequenceEqual(devices.Select(device => device.Id)) ||
                    !oldDevices.Select(device => device.Name).SequenceEqual(devices.Select(device => device.Name)))
                    RefreshOpenWindows();
                else if (!string.Equals(oldId, currentDeviceId, StringComparison.Ordinal))
                    RefreshOutputSelection();
            }
            catch { }

            try
            {
                UpdateTrayIcon();
            }
            catch { }
        }

        public void SyncTrayIcon()
        {
            try
            {
                currentDeviceId = AudioManager.GetDefaultRenderDeviceId();
                UpdateTrayIcon();
            }
            catch { }
        }

        private void RefreshDevices()
        {
            devices = AudioManager.GetRenderDevices();
            currentDeviceId = AudioManager.GetDefaultRenderDeviceId();

            var changed = RefreshCycleDeviceIds();
            if (RefreshDeviceMarkIds())
            {
                changed = true;
            }

            if (changed)
            {
                SaveConfig();
            }
        }

        private bool RefreshCycleDeviceIds()
        {
            var changed = false;
            var distinctIds = config.CycleDeviceIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (distinctIds.Count != config.CycleDeviceIds.Count)
            {
                config.CycleDeviceIds = distinctIds;
                changed = true;
            }

            foreach (var device in devices)
            {
                var selectedById = config.CycleDeviceIds.Contains(device.Id);
                var selection = config.CycleDevices.FirstOrDefault(s =>
                    string.Equals(s.DeviceId, device.Id, StringComparison.Ordinal) ||
                    (!string.IsNullOrWhiteSpace(s.DeviceName) && string.Equals(s.DeviceName, device.Name, StringComparison.Ordinal)));

                if (selection != null && !selectedById)
                {
                    config.CycleDeviceIds.Add(device.Id);
                    selectedById = true;
                    changed = true;
                }

                if (!selectedById)
                {
                    continue;
                }

                if (selection == null)
                {
                    config.CycleDevices.Add(new DeviceSelection { DeviceId = device.Id, DeviceName = device.Name });
                    changed = true;
                    continue;
                }

                if (!string.Equals(selection.DeviceId, device.Id, StringComparison.Ordinal))
                {
                    selection.DeviceId = device.Id;
                    changed = true;
                }

                if (!string.Equals(selection.DeviceName, device.Name, StringComparison.Ordinal))
                {
                    selection.DeviceName = device.Name;
                    changed = true;
                }
            }

            return changed;
        }

        private bool RefreshDeviceMarkIds()
        {
            var changed = false;
            foreach (var device in devices)
            {
                var exactMark = config.Marks.FirstOrDefault(m => string.Equals(m.DeviceId, device.Id, StringComparison.Ordinal));
                if (exactMark != null)
                {
                    if (!string.Equals(exactMark.DeviceName, device.Name, StringComparison.Ordinal))
                    {
                        exactMark.DeviceName = device.Name;
                        changed = true;
                    }

                    continue;
                }

                var nameMark = config.Marks.FirstOrDefault(m => string.Equals(m.DeviceName, device.Name, StringComparison.Ordinal));
                if (nameMark != null)
                {
                    nameMark.DeviceId = device.Id;
                    changed = true;
                }
            }

            return changed;
        }

        private void RebuildMenu()
        {
            var menu = CreateThemedContextMenu();

            var panelItem = new ToolStripMenuItem("打开面板") { AutoSize = false, Height = 34 };
            panelItem.Click += delegate { ShowTrayPanel(Cursor.Position); };
            menu.Items.Add(panelItem);

            var openItem = new ToolStripMenuItem("偏好设置") { AutoSize = false, Height = 34 };
            openItem.Click += delegate { ShowTrayPanel(Cursor.Position, SettingsForm.SettingsTab); };
            menu.Items.Add(openItem);

            var refreshItem = new ToolStripMenuItem("\u5237\u65b0\u8bbe\u5907") { AutoSize = false, Height = 34 };
            refreshItem.Click += delegate { RefreshAll(); };
            menu.Items.Add(refreshItem);

            menu.Items.Add(new ToolStripSeparator());
            var exitItem = new ToolStripMenuItem("\u9000\u51fa") { AutoSize = false, Height = 34 };
            exitItem.Click += delegate { ExitThread(); };
            menu.Items.Add(exitItem);
            ApplyMenuTheme(menu.Items);

            var oldMenu = notifyIcon.ContextMenuStrip;
            notifyIcon.ContextMenuStrip = menu;
            if (oldMenu != null)
            {
                oldMenu.Dispose();
            }
        }

        private ContextMenuStrip CreateThemedContextMenu()
        {
            return new ContextMenuStrip();
        }

        private void ApplyMenuTheme(ToolStripItemCollection items)
        {
            if (items.Count > 0)
            {
                new MenuAppearance(darkMode).Apply((ToolStripDropDownMenu)items[0].Owner);
            }
        }

        private void SetCycleEnabled(string deviceId, bool enabled)
        {
            var deviceName = GetKnownDeviceName(deviceId);
            config.CycleDeviceIds.RemoveAll(id => string.Equals(id, deviceId, StringComparison.Ordinal));
            config.CycleDevices.RemoveAll(selection =>
                string.Equals(selection.DeviceId, deviceId, StringComparison.Ordinal) ||
                (!string.IsNullOrWhiteSpace(deviceName) && string.Equals(selection.DeviceName, deviceName, StringComparison.Ordinal)));

            if (enabled)
            {
                config.CycleDeviceIds.Add(deviceId);
                config.CycleDevices.Add(new DeviceSelection { DeviceId = deviceId, DeviceName = deviceName });
            }

            SaveConfig();
            RefreshOpenWindows();
        }

        private void SetDeviceMark(string deviceId, string colorName, string fallbackName = null)
        {
            var deviceName = GetKnownDeviceName(deviceId);
            if (string.IsNullOrWhiteSpace(deviceName)) deviceName = fallbackName;
            config.Marks.RemoveAll(mark =>
                string.Equals(mark.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(deviceName) && string.Equals(mark.DeviceName, deviceName, StringComparison.Ordinal)));
            if (!string.IsNullOrWhiteSpace(colorName))
            {
                config.Marks.Add(new DeviceMark { DeviceId = deviceId, DeviceName = deviceName, ColorName = colorName });
            }

            SaveConfig();
            UpdateTrayIcon();
            RefreshOpenWindows();
        }

        private void SwitchNextDevice()
        {
            RefreshDevices();
            var ids = devices
                .Where(IsCycleDevice)
                .Select(d => d.Id)
                .ToList();

            if (ids.Count == 0)
            {
                return;
            }

            var currentIndex = ids.FindIndex(id => string.Equals(id, currentDeviceId, StringComparison.Ordinal));
            var nextIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % ids.Count;
            SwitchToDevice(ids[nextIndex]);
        }

        private void SwitchToDevice(string deviceId)
        {
            if (string.Equals(deviceId, currentDeviceId, StringComparison.Ordinal) || !devices.Any(device => string.Equals(device.Id, deviceId, StringComparison.Ordinal)))
            {
                return;
            }

            AudioManager.SetDefaultRenderDevice(deviceId);
            System.Threading.Thread.Sleep(150);
            RefreshDevices();
            UpdateTrayIcon();
            RefreshOutputSelection();
        }

        private string GetDeviceName(string deviceId)
        {
            var deviceName = GetKnownDeviceName(deviceId);
            return deviceName == null ? "Unknown audio device" : deviceName;
        }

        private string GetKnownDeviceName(string deviceId)
        {
            var device = devices.FirstOrDefault(d => string.Equals(d.Id, deviceId, StringComparison.Ordinal));
            return device == null ? null : device.Name;
        }

        private bool IsCycleDevice(AudioDevice device)
        {
            return config.CycleDeviceIds.Contains(device.Id) ||
                config.CycleDevices.Any(selection =>
                    string.Equals(selection.DeviceId, device.Id, StringComparison.Ordinal) ||
                    (!string.IsNullOrWhiteSpace(selection.DeviceName) && string.Equals(selection.DeviceName, device.Name, StringComparison.Ordinal)));
        }

        private string GetMark(string deviceId)
        {
            var mark = config.Marks.FirstOrDefault(m => string.Equals(m.DeviceId, deviceId, StringComparison.Ordinal));
            if (mark == null)
            {
                var deviceName = GetKnownDeviceName(deviceId);
                if (!string.IsNullOrWhiteSpace(deviceName))
                {
                    mark = config.Marks.FirstOrDefault(m => string.Equals(m.DeviceName, deviceName, StringComparison.Ordinal));
                }
            }

            return mark == null ? null : mark.ColorName;
        }

        public bool TryResolveColor(string colorName, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrWhiteSpace(colorName)) return false;
            if (knownColors.TryGetValue(colorName, out color)) return true;
            var trimmed = colorName.Trim();
            if (trimmed.StartsWith("#", StringComparison.Ordinal) && (trimmed.Length == 7 || trimmed.Length == 9))
            {
                try
                {
                    color = ColorTranslator.FromHtml(trimmed);
                    return true;
                }
                catch { }
            }
            return false;
        }

        private Color GetCurrentColor()
        {
            var mark = GetMark(currentDeviceId);
            Color color;
            return TryResolveColor(mark, out color) ? color : Color.FromArgb(107, 114, 128);
        }

        private bool TryGetCurrentInputColor(out Color color)
        {
            color = Color.Empty;
            string inputId = null;
            try { inputId = AudioManager.GetDefaultDeviceId(EDataFlow.ECapture); }
            catch { }
            if (string.IsNullOrWhiteSpace(inputId)) return false;
            var mark = config.Marks.FirstOrDefault(m => string.Equals(m.DeviceId, inputId, StringComparison.OrdinalIgnoreCase));
            return mark != null && TryResolveColor(mark.ColorName, out color);
        }

        private void UpdateTrayIcon()
        {
            var volume = SafeGetVolume();
            var muted = SafeGetMute();
            var volumePercent = Math.Max(0, Math.Min(99, (int)Math.Round(volume * 100)));
            var color = GetCurrentColor();
            Color inputColor;
            var hasInputColor = TryGetCurrentInputColor(out inputColor);
            var nextIconKey = string.Format("{0}-{1}-{2}-{3}-{4}-{5}-{6}-{7}-{8}-{9}",
                color.R, color.G, color.B, color.A, volumePercent, muted,
                hasInputColor, inputColor.R, inputColor.G, inputColor.B);

            if (!string.Equals(currentIconKey, nextIconKey, StringComparison.Ordinal))
            {
                var oldIcon = currentIcon;
                var oldBitmap = currentBitmap;
                var oldHandle = currentIconHandle;

                var nextBitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var foregroundColor = GetReadableForegroundColor(color);
                var shadowColor = foregroundColor == Color.White ? Color.FromArgb(145, 0, 0, 0) : Color.FromArgb(115, 255, 255, 255);
                using (var graphics = Graphics.FromImage(nextBitmap))
                using (var backgroundPath = UiDrawing.RoundedRectangle(new Rectangle(1, 1, 30, 30), 7))
                using (var backgroundBrush = new SolidBrush(color))
                using (var textBrush = new SolidBrush(foregroundColor))
                using (var shadowBrush = new SolidBrush(shadowColor))
                using (var muteShadowPen = new Pen(shadowColor, 3))
                using (var mutePen = new Pen(foregroundColor, 3))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.Clear(Color.Transparent);
                    graphics.FillPath(backgroundBrush, backgroundPath);

                    // Diagonal sliced bottom-right corner inside the rounded square for input device color
                    if (hasInputColor)
                    {
                        var state = graphics.Save();
                        graphics.SetClip(backgroundPath);
                        var cut = new[]
                        {
                            new PointF(18.5f, 32f),
                            new PointF(32f, 18.5f),
                            new PointF(32f, 32f)
                        };
                        var sepColor = foregroundColor == Color.White
                            ? Color.FromArgb(235, 255, 255, 255)
                            : Color.FromArgb(210, 28, 28, 32);
                        using (var cornerBrush = new SolidBrush(inputColor))
                        using (var sepPen = new Pen(sepColor, 1.5f))
                        {
                            graphics.FillPolygon(cornerBrush, cut);
                            graphics.DrawLine(sepPen, 18.5f, 32f, 32f, 18.5f);
                        }
                        graphics.Restore(state);
                    }

                    if (muted)
                    {
                        graphics.DrawEllipse(muteShadowPen, 8.5f, 8.5f, 15f, 15f);
                        graphics.DrawLine(muteShadowPen, 10.5f, 23.5f, 23.5f, 10.5f);
                        graphics.DrawEllipse(mutePen, 8f, 8f, 15f, 15f);
                        graphics.DrawLine(mutePen, 10f, 23f, 23f, 10f);
                    }
                    else
                    {
                        var displayText = volumePercent.ToString();
                        var emSize = volumePercent >= 10 ? 19.5f : 22.5f;
                        using (var family = new FontFamily("Segoe UI"))
                        using (var glyphPath = new GraphicsPath())
                        using (var format = StringFormat.GenericTypographic)
                        {
                            glyphPath.AddString(displayText, family, (int)FontStyle.Bold, emSize, PointF.Empty, format);
                            var bounds = glyphPath.GetBounds();
                            if (bounds.Width > 0 && bounds.Height > 0)
                            {
                                var dx = (32f - bounds.Width) / 2f - bounds.Left;
                                var dy = (32f - bounds.Height) / 2f - bounds.Top;
                                using (var shadowMatrix = new Matrix(1, 0, 0, 1, dx + 0.8f, dy + 1.0f))
                                using (var shadowPath = (GraphicsPath)glyphPath.Clone())
                                {
                                    shadowPath.Transform(shadowMatrix);
                                    graphics.FillPath(shadowBrush, shadowPath);
                                }
                                using (var textMatrix = new Matrix(1, 0, 0, 1, dx, dy))
                                {
                                    glyphPath.Transform(textMatrix);
                                    graphics.FillPath(textBrush, glyphPath);
                                }
                            }
                        }
                    }
                }

                var nextHandle = nextBitmap.GetHicon();
                var nextIcon = Icon.FromHandle(nextHandle);
                currentBitmap = nextBitmap;
                currentIconHandle = nextHandle;
                currentIcon = nextIcon;
                notifyIcon.Icon = currentIcon;
                currentIconKey = nextIconKey;

                DisposeIconObjects(oldIcon, oldBitmap, oldHandle);
            }

            SetNotifyText(string.Format("AudioTray: {0} ({1})", GetDeviceName(currentDeviceId), muted ? "\u5df2\u9759\u97f3" : volumePercent + "%"));
        }

        private static Color GetReadableForegroundColor(Color background)
        {
            var luminance = (background.R * 299 + background.G * 587 + background.B * 114) / 1000;
            return luminance > 155 ? Color.FromArgb(30, 30, 30) : Color.White;
        }

        private static float SafeGetVolume()
        {
            try
            {
                return AudioManager.GetDefaultRenderVolume();
            }
            catch
            {
                return 0;
            }
        }

        private static bool SafeGetMute()
        {
            try
            {
                return AudioManager.GetDefaultRenderMute();
            }
            catch
            {
                return false;
            }
        }

        private void SetNotifyText(string text)
        {
            notifyIcon.Text = text.Length > 63 ? text.Substring(0, 60) + "..." : text;
        }

        private void DisposeIconState()
        {
            notifyIcon.Icon = null;
            DisposeIconObjects(currentIcon, currentBitmap, currentIconHandle);
            currentIcon = null;
            currentBitmap = null;
            currentIconHandle = IntPtr.Zero;
            currentIconKey = null;
        }

        private void DisposeIconObjects(Icon icon, Bitmap bitmap, IntPtr handle)
        {
            if (icon != null)
            {
                icon.Dispose();
            }

            if (bitmap != null)
            {
                bitmap.Dispose();
            }

            if (handle != IntPtr.Zero)
            {
                DestroyIcon(handle);
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public void ShowSettings(int? tab = null)
        {
            if (trayPanel != null && !trayPanel.IsClosed) trayPanel.HideFlyout();
            if (settingsForm == null || settingsForm.IsDisposed)
            {
                settingsForm = new SettingsForm(this);
            }

            settingsForm.SelectTab(SettingsForm.SettingsTab);
            settingsForm.RefreshFromContext();
            settingsForm.Show();
            settingsForm.WindowState = FormWindowState.Normal;
            settingsForm.Activate();
        }

        private void ShowTrayPanel(Point anchor, int? targetTab = null)
        {
            ApplyCurrentTheme();
            if (trayPanel == null || trayPanel.IsClosed)
            {
                trayPanel = new TrayFlyoutWindow(this);
            }

            try
            {
                RefreshDevices();
                UpdateTrayIcon();
            }
            catch (COMException) { }
            trayPanel.ShowNearTray(anchor, targetTab);
        }

        private void RefreshOpenWindows()
        {
            if (settingsForm != null && settingsForm.Visible) settingsForm.RefreshFromContext();
            if (trayPanel != null && trayPanel.IsVisible) trayPanel.RefreshFromContext();
        }

        private void RefreshOutputSelection()
        {
            if (settingsForm != null && settingsForm.Visible) settingsForm.RefreshCurrentDeviceStateFromContext();
            if (trayPanel != null && trayPanel.IsVisible) trayPanel.RefreshCurrentDeviceStateFromContext();
        }

        public IReadOnlyList<AudioDevice> Devices
        {
            get { return devices; }
        }

        public string CurrentDeviceId
        {
            get { return currentDeviceId; }
        }

        public AppConfig Config
        {
            get { return config; }
        }

        public ThemeMode SelectedTheme
        {
            get { return config.Theme ?? (config.DarkMode ? ThemeMode.Dark : ThemeMode.Light); }
        }

        public bool IsDarkMode { get { return darkMode; } }

        public IReadOnlyDictionary<string, Color> KnownColors
        {
            get { return knownColors; }
        }

        public void RefreshAll()
        {
            RefreshDevices();
            UpdateTrayIcon();
            RefreshOpenWindows();
        }

        public void ToggleCycleDevice(string deviceId, bool enabled)
        {
            SetCycleEnabled(deviceId, enabled);
        }

        public void ApplyDeviceMark(string deviceId, string colorName, string fallbackName = null)
        {
            SetDeviceMark(deviceId, colorName, fallbackName);
        }

        public void TestSwitch()
        {
            SwitchNextDevice();
        }

        public void SelectDevice(string deviceId)
        {
            SwitchToDevice(deviceId);
        }

        public bool IsInputCycleDevice(string id)
        {
            return config.InputCycleDeviceIds.Contains(id, StringComparer.OrdinalIgnoreCase);
        }

        public void ToggleInputCycleDevice(string id, bool enabled)
        {
            if (IsInputCycleDevice(id) == enabled) return;
            if (enabled) config.InputCycleDeviceIds.Add(id);
            else config.InputCycleDeviceIds.RemoveAll(value => string.Equals(value, id, StringComparison.OrdinalIgnoreCase));
            SaveConfig();
        }

        public bool IsMixerAppHidden(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || config.HiddenMixerAppIds == null) return false;
            return config.HiddenMixerAppIds.Contains(id, StringComparer.OrdinalIgnoreCase);
        }

        public void SetMixerAppHidden(string id, bool hidden)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            if (config.HiddenMixerAppIds == null) config.HiddenMixerAppIds = new List<string>();
            if (IsMixerAppHidden(id) == hidden) return;
            if (hidden) config.HiddenMixerAppIds.Add(id);
            else config.HiddenMixerAppIds.RemoveAll(value => string.Equals(value, id, StringComparison.OrdinalIgnoreCase));
            SaveConfig();
            if (trayPanel != null && trayPanel.IsVisible) trayPanel.RefreshFromContext();
        }

        public void SelectInputDevice(string id)
        {
            if (!string.Equals(id, AudioManager.GetDefaultDeviceId(EDataFlow.ECapture), StringComparison.OrdinalIgnoreCase))
            {
                AudioControls.SetDefaultInput(id);
                UpdateTrayIcon();
            }
        }

        internal static string GetNextInputDeviceId(IEnumerable<InputDeviceState> inputs, Func<string, bool> selected)
        {
            var candidates = inputs.Where(device => selected(device.Id)).ToList();
            if (candidates.Count == 0) return null;
            var currentIndex = candidates.FindIndex(device => device.IsDefault);
            return candidates[(currentIndex + 1) % candidates.Count].Id;
        }

        private void SwitchNextInputDevice()
        {
            try
            {
                var id = GetNextInputDeviceId(AudioControls.GetInputs(), IsInputCycleDevice);
                if (id != null) SelectInputDevice(id);
            }
            catch (COMException)
            {
                ShowInputSwitchError();
            }
            catch (InvalidOperationException)
            {
                ShowInputSwitchError();
            }
        }

        private void ShowInputSwitchError()
        {
            notifyIcon.ShowBalloonTip(1800, "AudioTray", "无法切换输入设备。设备可能已断开。", ToolTipIcon.Warning);
        }

        public void UpdateCommandName(string commandName)
        {
            config.CommandName = string.IsNullOrWhiteSpace(commandName) ? "Default command" : commandName.Trim();
            SaveConfig();
        }

        public void SetTheme(ThemeMode theme)
        {
            config.Theme = theme;
            config.DarkMode = ThemePreference.IsDark(theme);
            SaveConfig();
            ApplyCurrentTheme();
        }

        private void ApplyCurrentTheme()
        {
            var next = ThemePreference.IsDark(SelectedTheme);
            if (next == darkMode) return;
            darkMode = next;
            RebuildMenu();
            if (settingsForm != null && !settingsForm.IsDisposed) settingsForm.ApplyTheme();
            if (trayPanel != null && !trayPanel.IsClosed) trayPanel.ApplyTheme();
        }

        public bool IsAutoStartEnabled()
        {
            return StartupManager.IsEnabled();
        }

        public void SetAutoStart(bool enabled)
        {
            StartupManager.SetEnabled(enabled);
        }

        public bool IsHotkeyRegistered(bool input)
        {
            return (input ? inputHotkeyWindow : hotkeyWindow).Registered;
        }

        public bool UpdateHotkey(uint modifiers, uint key, bool input)
        {
            if (key == 0 || !(input ? inputHotkeyWindow : hotkeyWindow).Register(modifiers, key)) return false;

            if (input)
            {
                config.InputHotkeyModifiers = modifiers;
                config.InputHotkeyKey = key;
            }
            else
            {
                config.HotkeyModifiers = modifiers;
                config.HotkeyKey = key;
            }
            SaveConfig();
            RebuildMenu();
            return true;
        }

        public static string FormatHotkey(uint modifiers, uint key)
        {
            var parts = new List<string>();
            if ((modifiers & HotkeyWindow.ModControl) != 0) parts.Add("Ctrl");
            if ((modifiers & HotkeyWindow.ModAlt) != 0) parts.Add("Alt");
            if ((modifiers & HotkeyWindow.ModShift) != 0) parts.Add("Shift");
            if ((modifiers & HotkeyWindow.ModWin) != 0) parts.Add("Win");
            parts.Add(((Keys)key).ToString());
            return string.Join(" + ", parts);
        }

    }

    internal static class UiDrawing
    {
        public static GraphicsPath RoundedRectangle(Rectangle rect, int radius)
        {
            var diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class SettingsForm : Form
    {
        internal const int InputTab = 1;
        internal const int MixerTab = 2;
        internal const int SettingsTab = 3;
        private readonly TrayAppContext context;
        private readonly bool isTrayPanel;
        private readonly Label hotkeyBox;
        private readonly Button editHotkeyButton;
        private readonly Label inputHotkeyBox;
        private readonly Button editInputHotkeyButton;
        private readonly TopTabBar topTabs;
        private readonly Label pageTitleLabel;
        private readonly Label pageDescriptionLabel;
        private readonly TableLayoutPanel mainPage;
        private readonly TableLayoutPanel settingsPage;
        private readonly AudioControlPage inputPage;
        private readonly AudioControlPage mixerPage;
        private readonly OutputVolumePanel outputVolume;
        private readonly ThemedScrollPanel deviceScroll;
        private readonly Panel trayFooter;
        private readonly Panel trayTopSeparator;
        private readonly Panel trayBottomSeparator;
        private Point? lastTrayAnchor;
        private ToolStripDropDown colorMenu;
        private readonly FlowLayoutPanel deviceList;
        private readonly FlowLayoutPanel settingsList;
        private bool editingHotkey;
        private bool editingInputHotkey;
        private bool refreshing;
        private bool deviceResizePending;
        private bool settingsResizePending;
        private readonly ToolTip trayTips;
        private static readonly Font DeviceTitleFont = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private static readonly Font RowLabelFont = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private static Font CreateCompactFont(float dipSize, FontStyle style = FontStyle.Regular)
        {
            return new Font("Microsoft YaHei UI", Dpi.Sf(dipSize), style, GraphicsUnit.Pixel);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                if (isTrayPanel)
                {
                    cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW (hide from Alt+Tab)
                    if (!WindowChrome.SupportsWin11Corners)
                    {
                        cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW fallback
                    }
                }
                return cp;
            }
        }

        public SettingsForm(TrayAppContext context, bool isTrayPanel = false)
        {
            this.context = context;
            this.isTrayPanel = isTrayPanel;

            Text = "AudioTray 设置";
            Icon = AppIcon.Load();
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(520, 380);
            Size = new Size(560, 410);
            if (isTrayPanel)
            {
                trayTips = new ToolTip();
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                MinimumSize = Size.Empty;
                Size = new Size(Dpi.S(326), Dpi.S(260));
                KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode != Keys.Escape || colorMenu != null) return;
                    e.SuppressKeyPress = true;
                    Hide();
                };
            }
            BackColor = Color.FromArgb(38, 38, 38);
            ForeColor = Color.FromArgb(245, 245, 245);
            Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;
            KeyPreview = true;
            KeyDown += HotkeyBoxOnKeyDown;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(38, 38, 38),
                ColumnCount = 1,
                RowCount = isTrayPanel ? 5 : 3
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, isTrayPanel ? 0 : 72));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, isTrayPanel ? Dpi.S(50) : 0));
            if (isTrayPanel)
            {
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi.S(7)));
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi.S(48)));
            }
            else
            {
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            }
            Controls.Add(root);

            var heading = new Panel { Dock = DockStyle.Fill, Margin = new Padding(27, 10, 27, 0) };
            pageTitleLabel = new Label
            {
                AutoSize = false,
                Location = new Point(0, 0),
                Size = new Size(350, 32),
                Text = "\u58f0\u97f3\u8f93\u51fa",
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = Color.FromArgb(245, 245, 245),
                BackColor = Color.FromArgb(38, 38, 38)
            };
            pageDescriptionLabel = new Label
            {
                AutoSize = false,
                Location = new Point(0, 33),
                Size = new Size(520, 24),
                Text = "\u52fe\u9009\u8bbe\u5907\u53c2\u4e0e\u5feb\u6377\u5207\u6362",
                Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = Color.FromArgb(173, 173, 173),
                BackColor = Color.FromArgb(38, 38, 38),
                Tag = "secondary",
                AutoEllipsis = true
            };
            heading.Controls.Add(pageTitleLabel);
            heading.Controls.Add(pageDescriptionLabel);
            if (isTrayPanel)
            {
                heading.Visible = false;
            }
            heading.Resize += delegate
            {
                pageTitleLabel.Width = Math.Max(0, heading.ClientSize.Width);
                pageDescriptionLabel.Width = Math.Max(0, heading.ClientSize.Width);
            };
            root.Controls.Add(heading, 0, 0);

            topTabs = new TopTabBar(isTrayPanel)
            {
                Dock = DockStyle.Fill,
                FlyoutStyle = isTrayPanel,
                Visible = isTrayPanel,
                Margin = isTrayPanel ? new Padding(Dpi.S(12), Dpi.S(10), Dpi.S(12), Dpi.S(6)) : new Padding(27, 0, 27, 4),
                BackColor = Color.FromArgb(38, 38, 38),
                ForeColor = Color.FromArgb(173, 173, 173),
                ActiveColor = Color.FromArgb(57, 57, 57),
                HoverColor = Color.FromArgb(48, 48, 48),
                TrackColor = Color.FromArgb(43, 43, 43),
                BorderColor = Color.FromArgb(62, 62, 62),
                TextColor = Color.FromArgb(173, 173, 173),
                ActiveTextColor = Color.FromArgb(245, 245, 245)
            };
            topTabs.SelectedIndexChanged += delegate
            {
                var keepNavigationFocus = topTabs.Focused;
                ShowSelectedPage();
                if (keepNavigationFocus) topTabs.Focus();
            };
            root.Controls.Add(topTabs, 0, 1);

            var pages = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            if (isTrayPanel)
            {
                var topSepHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(Dpi.S(12), Dpi.S(3), Dpi.S(12), Dpi.S(3)) };
                trayTopSeparator = new Panel { Dock = DockStyle.Top, Height = 1 };
                topSepHost.Controls.Add(trayTopSeparator);
                root.Controls.Add(topSepHost, 0, 2);
                root.Controls.Add(pages, 0, 3);

                trayFooter = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(Dpi.S(12), 0, Dpi.S(12), Dpi.S(10)) };
                trayBottomSeparator = new Panel { Dock = DockStyle.Top, Height = 1 };
                var footerGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    Margin = Padding.Empty,
                    Padding = new Padding(0, Dpi.S(8), 0, 0),
                    ColumnCount = 2,
                    RowCount = 1
                };
                footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                footerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                var refreshBtn = new FlyoutToolbarButton("刷新", FlyoutToolbarIcon.Refresh)
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 0, Dpi.S(4), 0)
                };
                refreshBtn.Click += delegate
                {
                    try { context.RefreshAll(); }
                    catch (COMException) { }
                    if (inputPage != null && inputPage.Visible) inputPage.RefreshNow();
                    if (mixerPage != null && mixerPage.Visible) mixerPage.RefreshNow();
                    if (mainPage != null && mainPage.Visible) outputVolume.RefreshValues();
                    UpdateTrayPanelHeight();
                };
                var settingsBtn = new FlyoutToolbarButton("设置", FlyoutToolbarIcon.Settings)
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(Dpi.S(4), 0, 0, 0)
                };
                settingsBtn.Click += delegate { context.ShowSettings(SettingsTab); };

                footerGrid.Controls.Add(refreshBtn, 0, 0);
                footerGrid.Controls.Add(settingsBtn, 1, 0);
                trayFooter.Controls.Add(footerGrid);
                trayFooter.Controls.Add(trayBottomSeparator);
                root.Controls.Add(trayFooter, 0, 4);
            }
            else
            {
                root.Controls.Add(pages, 0, 2);
            }

            mainPage = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = isTrayPanel ? new Padding(Dpi.S(12), Dpi.S(2), Dpi.S(12), Dpi.S(6)) : new Padding(24, 0, 24, 20),
                BackColor = Color.FromArgb(38, 38, 38),
                ColumnCount = 1,
                RowCount = 2
            };
            mainPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            outputVolume = new OutputVolumePanel(isTrayPanel) { Dock = DockStyle.Fill, Margin = isTrayPanel ? Padding.Empty : new Padding(3, 0, 3, 0) };
            mainPage.RowStyles.Add(new RowStyle(SizeType.Absolute, outputVolume.Height));
            mainPage.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            mainPage.Controls.Add(outputVolume, 0, 0);
            pages.Controls.Add(mainPage);

            hotkeyBox = MakeHotkeyDisplay();
            inputHotkeyBox = MakeHotkeyDisplay();
            editHotkeyButton = MakeButton("\u4fee\u6539", 10.5F);
            editHotkeyButton.Click += delegate
            {
                StartHotkeyEdit(false);
            };
            editInputHotkeyButton = MakeButton("\u4fee\u6539", 10.5F);
            editInputHotkeyButton.Click += delegate { StartHotkeyEdit(true); };

            deviceScroll = new ThemedScrollPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(38, 38, 38)
            };
            deviceList = deviceScroll.Content;
            deviceList.Padding = new Padding(0, isTrayPanel ? Dpi.S(4) : 12, 0, isTrayPanel ? Dpi.S(2) : 0);
            deviceList.Resize += delegate { ScheduleDeviceRowResize(); };
            mainPage.Controls.Add(deviceScroll, 0, 1);

            settingsPage = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 0, 24, 20),
                BackColor = Color.FromArgb(38, 38, 38),
                ColumnCount = 1,
                RowCount = 1,
                Visible = false
            };
            settingsPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            settingsPage.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            pages.Controls.Add(settingsPage);

            var settingsScroll = new ThemedScrollPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(38, 38, 38)
            };
            settingsList = settingsScroll.Content;
            settingsList.Padding = new Padding(0, 12, 0, 0);
            settingsList.Resize += delegate { ScheduleSettingsRowResize(); };
            settingsPage.Controls.Add(settingsScroll, 0, 0);

            inputPage = new AudioControlPage(true, context, isTrayPanel) { Visible = false };
            mixerPage = new AudioControlPage(false, context, isTrayPanel) { Visible = false };
            if (isTrayPanel)
            {
                inputPage.PreferredHeightChanged += delegate { UpdateTrayPanelHeight(); };
                mixerPage.PreferredHeightChanged += delegate { UpdateTrayPanelHeight(); };
            }
            pages.Controls.Add(inputPage);
            pages.Controls.Add(mixerPage);

            Shown += delegate
            {
                editingHotkey = false;
                RefreshHotkeyText();
                if (!isTrayPanel)
                {
                    SelectTab(SettingsTab);
                    ShowSelectedPage();
                }
                ActiveControl = isTrayPanel ? (Control)deviceList : settingsList;
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTheme();
        }

        public void ShowNearTray(Point anchor)
        {
            Dpi.UpdateForPoint(anchor);
            lastTrayAnchor = anchor;
            if (inputPage.Visible) inputPage.RefreshNow(false);
            else if (mixerPage.Visible) mixerPage.RefreshNow(false);
            UpdateTrayPanelHeight();
            PositionNearTray(anchor);
            Show();
            Activate();
        }

        private void PositionNearTray(Point anchor)
        {
            var workArea = Screen.FromPoint(anchor).WorkingArea;
            var gap = Dpi.S(8);
            var x = Math.Max(workArea.Left + gap, Math.Min(anchor.X - Width / 2, workArea.Right - Width - gap));
            var preferredY = anchor.Y - Height - gap;
            if (preferredY < workArea.Top + gap) preferredY = anchor.Y + gap;
            var y = Math.Max(workArea.Top + gap, Math.Min(preferredY, workArea.Bottom - Height - gap));
            Location = new Point(x, y);
        }

        private void UpdateTrayPanelHeight()
        {
            if (!isTrayPanel || IsDisposed) return;
            var anchor = lastTrayAnchor ?? Cursor.Position;
            var workArea = Screen.FromPoint(anchor).WorkingArea;
            var gap = Dpi.S(8);
            var targetWidth = Math.Min(Dpi.S(326), Math.Max(Dpi.S(240), workArea.Width - Dpi.S(16)));

            var chromeHeight = Dpi.S(50) + Dpi.S(7) + Dpi.S(48);
            int contentHeight;
            if (inputPage.Visible)
            {
                contentHeight = inputPage.GetPreferredHeight();
            }
            else if (mixerPage.Visible)
            {
                contentHeight = mixerPage.GetPreferredHeight();
            }
            else
            {
                contentHeight = mainPage.Padding.Vertical + outputVolume.Height + deviceScroll.RequiredContentHeight;
            }

            var minHeight = Dpi.S(160);
            var maxHeight = Math.Min(Dpi.S(460), workArea.Height - Dpi.S(24));
            var targetHeight = Math.Max(minHeight, Math.Min(maxHeight, chromeHeight + contentHeight + Dpi.S(4)));

            if (Width == targetWidth && Height == targetHeight) return;

            var targetX = Location.X;
            var targetY = Location.Y;
            if (Visible && lastTrayAnchor.HasValue)
            {
                targetY = Math.Max(workArea.Top + gap, Math.Min(Bottom - targetHeight, workArea.Bottom - targetHeight - gap));
            }
            SetBounds(targetX, targetY, targetWidth, targetHeight);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (isTrayPanel && colorMenu == null && Visible) Hide();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (!isTrayPanel || ClientSize.Width < 24 || ClientSize.Height < 24) return;
            if (WindowChrome.SupportsWin11Corners)
            {
                if (Region != null)
                {
                    var old = Region;
                    Region = null;
                    old.Dispose();
                }
                return;
            }
            using (var shape = UiDrawing.RoundedRectangle(ClientRectangle, Dpi.S(10)))
            {
                var old = Region;
                Region = new Region(shape);
                if (old != null) old.Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (colorMenu != null) colorMenu.Dispose();
                if (trayTips != null) trayTips.Dispose();
            }
            base.Dispose(disposing);
        }

        public void ApplyTheme()
        {
            var dark = context.IsDarkMode;
            var window = isTrayPanel
                ? (dark ? Color.FromArgb(34, 34, 36) : Color.FromArgb(247, 247, 249))
                : (dark ? Color.FromArgb(38, 38, 38) : Color.FromArgb(246, 246, 246));
            var surface = window;
            var panel = dark ? Color.FromArgb(48, 48, 48) : Color.White;
            var input = dark ? Color.FromArgb(44, 44, 44) : Color.White;
            var text = isTrayPanel
                ? (dark ? Color.FromArgb(242, 242, 244) : Color.FromArgb(28, 28, 30))
                : (dark ? Color.FromArgb(245, 245, 245) : Color.FromArgb(32, 32, 32));
            var secondary = isTrayPanel
                ? (dark ? Color.FromArgb(158, 158, 166) : Color.FromArgb(108, 108, 114))
                : (dark ? Color.FromArgb(173, 173, 173) : Color.FromArgb(103, 103, 103));
            var button = dark ? Color.FromArgb(48, 48, 48) : Color.FromArgb(235, 235, 235);
            var buttonHover = dark ? Color.FromArgb(57, 57, 57) : Color.FromArgb(224, 224, 224);

            BackColor = window;
            ForeColor = text;
            if (IsHandleCreated)
            {
                if (isTrayPanel) WindowChrome.ApplyFlyoutChrome(Handle, dark);
                else WindowChrome.SetDarkTitleBar(Handle, dark);
            }
            ApplyThemeToControls(Controls, surface, panel, input, text, secondary, button, buttonHover);
            if (isTrayPanel)
            {
                var sepColor = dark ? Color.FromArgb(50, 50, 54) : Color.FromArgb(228, 228, 232);
                if (trayTopSeparator != null) trayTopSeparator.BackColor = sepColor;
                if (trayBottomSeparator != null) trayBottomSeparator.BackColor = sepColor;
            }
        }

        private void ApplyThemeToControls(Control.ControlCollection controls, Color surface, Color panel, Color input, Color text, Color secondary, Color button, Color buttonHover)
        {
            var dark = context.IsDarkMode;
            foreach (Control control in controls)
            {
                if (control is OutputVolumePanel)
                {
                    ((OutputVolumePanel)control).ApplyTheme(dark);
                    continue;
                }
                if (control is ThemeModeRow)
                {
                    var themeRow = (ThemeModeRow)control;
                    themeRow.Mode = context.SelectedTheme;
                    themeRow.ApplyTheme(dark);
                    continue;
                }
                if (control is AudioControlPage)
                {
                    ((AudioControlPage)control).ApplyTheme(dark);
                    continue;
                }
                if (control is ThemedScrollPanel)
                {
                    ((ThemedScrollPanel)control).ApplyTheme(dark, surface);
                }
                else if (control is FlyoutToolbarButton)
                {
                    ((FlyoutToolbarButton)control).ApplyTheme(dark);
                    continue;
                }
                else if (control is TableLayoutPanel || control is FlowLayoutPanel)
                {
                    control.BackColor = surface;
                }
                else if (control is DeviceRowPanel)
                {
                    var row = (DeviceRowPanel)control;
                    row.SurfaceColor = row.CompactList ? surface : panel;
                    row.HoverColor = row.CompactList
                        ? (dark ? Color.FromArgb(45, 45, 49) : Color.FromArgb(239, 239, 242))
                        : buttonHover;
                    row.CurrentSurfaceColor = row.CompactList
                        ? (dark ? Color.FromArgb(43, 53, 55) : Color.FromArgb(234, 243, 244))
                        : (dark ? Color.FromArgb(52, 52, 52) : Color.FromArgb(241, 241, 241));
                    row.BorderColor = row.CompactList
                        ? (dark ? Color.FromArgb(50, 50, 54) : Color.FromArgb(228, 228, 232))
                        : (dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211));
                    row.CurrentBorderColor = row.CompactList
                        ? (dark ? Color.FromArgb(64, 82, 85) : Color.FromArgb(207, 226, 229))
                        : (dark ? Color.FromArgb(104, 104, 104) : Color.FromArgb(157, 157, 157));
                    row.IndicatorColor = dark ? Color.FromArgb(79, 179, 191) : Color.FromArgb(56, 149, 163);
                    row.UpdateSurfaceColor();
                    foreach (Control child in control.Controls)
                    {
                        child.BackColor = row.BackColor;
                    }
                }
                else if (control is TopTabBar)
                {
                    var tabBar = (TopTabBar)control;
                    tabBar.BackColor = surface;
                    tabBar.TextColor = secondary;
                    tabBar.ActiveTextColor = text;
                    tabBar.ActiveColor = buttonHover;
                    tabBar.HoverColor = button;
                    tabBar.TrackColor = dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(235, 235, 235);
                    tabBar.BorderColor = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211);
                    if (isTrayPanel)
                    {
                        tabBar.TrackColor = dark ? Color.FromArgb(24, 24, 26) : Color.FromArgb(234, 234, 239);
                        tabBar.BorderColor = dark ? Color.FromArgb(52, 52, 58) : Color.FromArgb(221, 221, 226);
                        tabBar.ActiveColor = dark ? Color.FromArgb(53, 53, 57) : Color.White;
                        tabBar.ActiveBorderColor = dark ? Color.FromArgb(68, 68, 74) : Color.FromArgb(214, 214, 220);
                        tabBar.HoverColor = dark ? Color.FromArgb(42, 42, 46) : Color.FromArgb(226, 226, 232);
                        tabBar.AccentColor = Color.Empty;
                    }
                    tabBar.Invalidate();
                }
                else if (control is CheckTile)
                {
                    var check = (CheckTile)control;
                    check.BackColor = control.Parent == null ? surface : control.Parent.BackColor;
                    check.CheckedColor = check.CompactBox
                        ? (dark ? Color.FromArgb(79, 179, 191) : Color.FromArgb(56, 149, 163))
                        : (dark ? Color.FromArgb(112, 112, 112) : Color.FromArgb(82, 82, 82));
                    check.UncheckedColor = check.CompactBox
                        ? (dark ? Color.FromArgb(34, 34, 36) : Color.White)
                        : (dark ? Color.FromArgb(44, 44, 44) : Color.White);
                    check.BorderColor = check.CompactBox
                        ? (dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(196, 196, 202))
                        : (dark ? Color.FromArgb(112, 112, 112) : Color.FromArgb(148, 148, 148));
                    check.MarkColor = Color.White;
                    check.SwitchKnobColor = dark || check.Checked
                        ? Color.FromArgb(250, 250, 250)
                        : Color.FromArgb(103, 103, 103);
                    check.FocusColor = dark ? Color.FromArgb(173, 173, 173) : Color.FromArgb(88, 88, 88);
                    check.HoverColor = check.CompactBox
                        ? (dark ? Color.FromArgb(48, 48, 52) : Color.FromArgb(236, 236, 240))
                        : buttonHover;
                    check.Invalidate();
                }
                else if (control is Button)
                {
                    control.BackColor = button;
                    control.ForeColor = text;
                    var buttonControl = (Button)control;
                    buttonControl.FlatAppearance.MouseOverBackColor = buttonHover;
                    buttonControl.FlatAppearance.MouseDownBackColor = buttonHover;
                    var roundedButton = control as RoundedButton;
                    if (roundedButton != null)
                    {
                        roundedButton.SurfaceColor = button;
                        roundedButton.HoverColor = buttonHover;
                        roundedButton.BorderColor = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211);
                        roundedButton.TextColor = text;
                    }
                }
                else if (control is ColorDotButton)
                {
                    var colorButton = (ColorDotButton)control;
                    colorButton.BackColor = colorButton.Compact && colorButton.Parent != null ? colorButton.Parent.BackColor : panel;
                    colorButton.SurfaceColor = input;
                    colorButton.BorderColor = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211);
                    colorButton.HoverColor = buttonHover;
                    colorButton.Invalidate();
                }
                else if (control == hotkeyBox || control == inputHotkeyBox)
                {
                    control.BackColor = input;
                    control.ForeColor = text;
                    var hotkeyDisplay = control as RoundedLabel;
                    if (hotkeyDisplay != null)
                    {
                        hotkeyDisplay.SurfaceColor = input;
                        hotkeyDisplay.BorderColor = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211);
                        hotkeyDisplay.TextColor = text;
                    }
                }
                else if (control is Panel)
                {
                    control.BackColor = surface;
                }
                else if (control is Label)
                {
                    control.ForeColor = control.Tag as string == "secondary" ? secondary : text;
                    control.BackColor = control.Parent is DeviceRowPanel ? control.Parent.BackColor : surface;
                    var multilineLabel = control as MultilineCenterLabel;
                    if (multilineLabel != null)
                    {
                        multilineLabel.TextColor = control.ForeColor;
                        multilineLabel.Invalidate();
                    }
                }

                ApplyThemeToControls(control.Controls, surface, panel, input, text, secondary, button, buttonHover);
            }
        }

        internal void SelectTab(int index)
        {
            topTabs.SelectedIndex = index;
        }

        private void ShowSelectedPage()
        {
            var index = topTabs.SelectedIndex;
            editingHotkey = false;
            RefreshHotkeyText();
            SuspendLayout();
            try
            {
                mainPage.Visible = index == 0;
                inputPage.Visible = index == InputTab;
                mixerPage.Visible = index == MixerTab;
                settingsPage.Visible = index == SettingsTab;
                if (!isTrayPanel) SetPageHeading(index);
                if (index == SettingsTab) RefreshSettingsPage();
                if (isTrayPanel)
                {
                    if (index == InputTab) inputPage.RefreshNow(false);
                    else if (index == MixerTab) mixerPage.RefreshNow(false);
                    UpdateTrayPanelHeight();
                }
            }
            finally
            {
                ResumeLayout(true);
            }
        }

        private void SetPageHeading(int index)
        {
            switch (index)
            {
                case InputTab:
                    pageTitleLabel.Text = "\u58f0\u97f3\u8f93\u5165";
                    pageDescriptionLabel.Text = "\u52fe\u9009\u8bbe\u5907\u53c2\u4e0e\u5feb\u6377\u5207\u6362";
                    break;
                case MixerTab:
                    pageTitleLabel.Text = "\u5e94\u7528\u97f3\u91cf";
                    pageDescriptionLabel.Text = "\u5355\u72ec\u8c03\u8282\u5404\u5e94\u7528\u7684\u64ad\u653e\u97f3\u91cf";
                    break;
                case SettingsTab:
                    pageTitleLabel.Text = "\u504f\u597d\u8bbe\u7f6e";
                    pageDescriptionLabel.Text = "\u5feb\u6377\u952e\u3001\u5916\u89c2\u4e0e\u542f\u52a8\u9009\u9879";
                    break;
                default:
                    pageTitleLabel.Text = "\u58f0\u97f3\u8f93\u51fa";
                    pageDescriptionLabel.Text = "\u52fe\u9009\u8bbe\u5907\u53c2\u4e0e\u5feb\u6377\u5207\u6362";
                    break;
            }
        }

        private void RefreshSettingsPage()
        {
            if (settingsList == null) return;

            settingsList.SuspendLayout();
            try
            {
                ClearSettingsRows();
                RefreshHotkeyText();
                settingsList.Controls.Add(MakeHotkeySettingRow("输出快捷键", hotkeyBox, editHotkeyButton));
                settingsList.Controls.Add(MakeHotkeySettingRow("输入快捷键", inputHotkeyBox, editInputHotkeyButton));
                settingsList.Controls.Add(new ThemeModeRow(context.SelectedTheme, context.SetTheme));
                settingsList.Controls.Add(MakeSettingRow("\u5f00\u673a\u81ea\u52a8\u542f\u52a8", context.IsAutoStartEnabled(), delegate(bool enabled)
                {
                    context.SetAutoStart(enabled);
                    RefreshSettingsPage();
                }));
                ResizeSettingsRows();
                ApplyTheme();
            }
            finally
            {
                settingsList.ResumeLayout();
            }
        }

        public void RefreshFromContext()
        {
            if (IsDisposed) return;

            refreshing = true;
            try
            {
                RefreshHotkeyText();
                deviceList.SuspendLayout();
                ClearDeviceRows();
                foreach (var device in context.Devices)
                {
                    deviceList.Controls.Add(MakeDeviceRow(device));
                }
                ResizeDeviceRows();
                if (settingsPage.Visible)
                {
                    RefreshSettingsPage();
                }
                ApplyTheme();
                if (isTrayPanel) UpdateTrayPanelHeight();
            }
            finally
            {
                deviceList.ResumeLayout();
                refreshing = false;
            }
        }

        public void RefreshCurrentDeviceStateFromContext()
        {
            if (IsDisposed) return;
            if (mainPage.Visible) outputVolume.RefreshValues();

            var foundCurrent = false;
            foreach (Control control in deviceList.Controls)
            {
                var row = control as DeviceRowPanel;
                if (row == null)
                {
                    continue;
                }

                var deviceId = row.Tag as string;
                var isCurrent = string.Equals(deviceId, context.CurrentDeviceId, StringComparison.Ordinal);
                foundCurrent = foundCurrent || isCurrent;
                row.SetCurrentState(isCurrent);
            }

            if (!foundCurrent)
            {
                RefreshFromContext();
            }
        }

        private Control MakeDeviceRow(AudioDevice device)
        {
            var compact = isTrayPanel;
            var rowHeight = compact ? Dpi.S(36) : Math.Max(60, DeviceTitleFont.Height + 18);
            var row = new DeviceRowPanel
            {
                Width = GetRowWidth(deviceList),
                Height = rowHeight,
                Margin = new Padding(0, 0, 0, compact ? Dpi.S(2) : 9),
                CompactList = compact,
                ShowCurrentIndicator = true,
                SurfaceColor = Color.FromArgb(48, 48, 48),
                HoverColor = Color.FromArgb(57, 57, 57),
                CurrentSurfaceColor = Color.FromArgb(52, 52, 52),
                BorderColor = Color.FromArgb(62, 62, 62),
                CurrentBorderColor = Color.FromArgb(104, 104, 104),
                IsCurrent = string.Equals(device.Id, context.CurrentDeviceId, StringComparison.Ordinal)
            };
            row.Tag = device.Id;
            row.AccessibleName = device.Name;
            row.SetCurrentState(row.IsCurrent);
            row.Cursor = Cursors.Hand;

            var selected = context.Config.CycleDeviceIds.Contains(device.Id);
            var checkSize = compact ? Dpi.S(18) : 24;
            var checkLeft = compact ? Dpi.S(8) : 12;
            var check = new CheckTile
            {
                Checked = selected,
                CompactBox = compact,
                AccessibleName = "\u53c2\u4e0e\u5feb\u6377\u5207\u6362\uff1a" + device.Name,
                AccessibleDescription = "\u52fe\u9009\u540e\u4f1a\u53c2\u4e0e\u70ed\u952e\u5faa\u73af\u5207\u6362",
                Location = new Point(checkLeft, (row.Height - checkSize) / 2),
                Size = new Size(checkSize, checkSize)
            };
            check.CheckedChanged += delegate
            {
                if (!refreshing)
                {
                    context.ToggleCycleDevice(device.Id, check.Checked);
                }
            };
            row.Controls.Add(check);

            var titleLeft = compact ? Dpi.S(32) : 46;
            var colorSize = compact ? Dpi.S(24) : 34;
            var colorRightOffset = compact ? Dpi.S(52) : 76;
            var titleRightPad = compact ? Dpi.S(58) : 85;
            var title = new MultilineCenterLabel
            {
                Text = device.Name,
                AutoSize = false,
                Location = new Point(titleLeft, 0),
                Size = new Size(Math.Max(1, row.Width - titleLeft - titleRightPad), row.Height - 2),
                ForeColor = Color.FromArgb(245, 245, 245),
                BackColor = row.BackColor,
                Font = compact ? CreateCompactFont(12F) : DeviceTitleFont,
                TextColor = Color.FromArgb(245, 245, 245),
                AccessibleName = device.Name
            };
            row.Controls.Add(title);

            EventHandler selectDevice = delegate { context.SelectDevice(device.Id); };
            row.Click += selectDevice;
            title.Click += selectDevice;
            title.Cursor = Cursors.Hand;

            var colorButton = new ColorDotButton
            {
                Size = new Size(colorSize, colorSize),
                Compact = compact,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(row.Width - colorRightOffset, (row.Height - colorSize) / 2),
                DotColor = GetDeviceColor(device.Id),
                AccessibleName = "\u8bbe\u5907\u989c\u8272\uff1a" + device.Name,
                ToolTipText = "\u8bbe\u7f6e\u8bbe\u5907\u989c\u8272"
            };
            colorButton.Click += delegate { ShowColorMenu(colorButton, device.Id); };
            row.Controls.Add(colorButton);
            AttachRowPointerTracking(row, check);
            AttachRowPointerTracking(row, title);
            AttachRowPointerTracking(row, colorButton);
            row.Resize += delegate
            {
                colorButton.Left = row.Width - colorRightOffset;
                title.Width = Math.Max(1, row.Width - titleLeft - titleRightPad);
            };

            return row;
        }

        private Control MakeHotkeySettingRow(string titleText, Label hotkeyBox, Button editHotkeyButton)
        {
            var row = new DeviceRowPanel
            {
                Width = GetRowWidth(settingsList),
                Height = 68,
                Margin = new Padding(0, 0, 0, 8),
                SurfaceColor = Color.FromArgb(48, 48, 48),
                HoverColor = Color.FromArgb(57, 57, 57),
                CurrentSurfaceColor = Color.FromArgb(48, 48, 48),
                BorderColor = Color.FromArgb(62, 62, 62),
                CurrentBorderColor = Color.FromArgb(104, 104, 104),
                IsCurrent = false
            };

            var title = new Label
            {
                Text = titleText,
                AutoSize = false,
                Location = new Point(18, 21),
                Size = new Size(134, 26),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(245, 245, 245),
                BackColor = row.BackColor,
                Font = RowLabelFont
            };
            row.Controls.Add(title);

            hotkeyBox.Dock = DockStyle.None;
            hotkeyBox.Location = new Point(160, 16);
            hotkeyBox.Size = new Size(Math.Max(80, row.Width - 258), 36);
            row.Controls.Add(hotkeyBox);

            editHotkeyButton.Dock = DockStyle.None;
            editHotkeyButton.Location = new Point(row.Width - 86, 17);
            editHotkeyButton.Size = new Size(68, 34);
            row.Controls.Add(editHotkeyButton);

            row.Resize += delegate
            {
                editHotkeyButton.Location = new Point(row.Width - 86, 17);
                hotkeyBox.Size = new Size(Math.Max(80, editHotkeyButton.Left - hotkeyBox.Left - 12), 36);
            };
            AttachRowPointerTracking(row, title);
            AttachRowPointerTracking(row, hotkeyBox);
            AttachRowPointerTracking(row, editHotkeyButton);

            return row;
        }

        private Control MakeSettingRow(string titleText, bool selected, Action<bool> apply)
        {
            var row = new DeviceRowPanel
            {
                Width = GetRowWidth(settingsList),
                Height = 68,
                Margin = new Padding(0, 0, 0, 8),
                SurfaceColor = Color.FromArgb(48, 48, 48),
                HoverColor = Color.FromArgb(57, 57, 57),
                CurrentSurfaceColor = Color.FromArgb(48, 48, 48),
                BorderColor = Color.FromArgb(62, 62, 62),
                CurrentBorderColor = Color.FromArgb(104, 104, 104),
                IsCurrent = false
            };

            var title = new Label
            {
                Text = titleText,
                AutoSize = false,
                Location = new Point(18, 21),
                Size = new Size(Math.Max(80, row.Width - 86), 26),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(245, 245, 245),
                BackColor = row.BackColor,
                Font = RowLabelFont
            };
            row.Controls.Add(title);

            var check = new CheckTile
            {
                Checked = selected,
                SwitchStyle = true,
                AccessibleName = titleText,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(row.Width - 62, 22),
                Size = new Size(42, 24)
            };
            check.CheckedChanged += delegate
            {
                if (!refreshing)
                {
                    apply(check.Checked);
                }
            };
            row.Controls.Add(check);

            EventHandler toggleSetting = delegate { check.Checked = !check.Checked; };
            row.Click += toggleSetting;
            title.Click += toggleSetting;
            row.Cursor = Cursors.Hand;
            title.Cursor = Cursors.Hand;

            row.Resize += delegate
            {
                check.Location = new Point(row.Width - 62, 22);
                title.Width = Math.Max(80, row.Width - 86);
            };
            AttachRowPointerTracking(row, title);
            AttachRowPointerTracking(row, check);

            return row;
        }

        private void ShowColorMenu(Control anchor, string deviceId)
        {
            var dark = context.IsDarkMode;
            var current = GetDeviceMark(deviceId);
            var choices = new List<ColorChoice>
            {
                new ColorChoice(null, "\u65e0", Color.FromArgb(120, 120, 120))
            };

            foreach (var colorName in context.KnownColors.Keys)
            {
                choices.Add(new ColorChoice(colorName, GetColorDisplayName(colorName), context.KnownColors[colorName]));
            }

            var dropDown = new ToolStripDropDown
            {
                AutoSize = false,
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                BackColor = dark ? Color.FromArgb(38, 38, 38) : Color.FromArgb(250, 250, 250),
                ForeColor = dark ? Color.FromArgb(245, 245, 245) : Color.FromArgb(32, 32, 32),
                Renderer = new ThemedMenuRenderer(new MenuAppearance(dark))
            };
            dropDown.SizeChanged += delegate
            {
                if (dropDown.Width < 20 || dropDown.Height < 20) return;
                var oldRegion = dropDown.Region;
                using (var path = UiDrawing.RoundedRectangle(new Rectangle(0, 0, dropDown.Width, dropDown.Height), 8))
                {
                    dropDown.Region = new Region(path);
                }
                if (oldRegion != null) oldRegion.Dispose();
            };

            var palette = new ColorPalettePanel(choices, current, dark)
            {
                Size = new Size(216, 176)
            };
            dropDown.Closed += delegate
            {
                // Closing continues to use the menu handle after raising Closed.
                BeginInvoke((MethodInvoker)delegate
                {
                    if (colorMenu == dropDown) colorMenu = null;
                    dropDown.Dispose();
                    if (isTrayPanel && !IsDisposed && Visible && !ContainsFocus && colorMenu == null) Hide();
                });
            };
            palette.ColorSelected += delegate(object sender, ColorSelectedEventArgs e)
            {
                dropDown.Close(ToolStripDropDownCloseReason.ItemClicked);
                if (string.Equals(e.ColorName, ColorPalettePanel.CustomChoiceKey, StringComparison.Ordinal))
                {
                    PickCustomColor(deviceId);
                    return;
                }
                context.ApplyDeviceMark(deviceId, e.ColorName);
            };

            var host = new ToolStripControlHost(palette)
            {
                AutoSize = false,
                Size = palette.Size,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            dropDown.Items.Add(host);
            dropDown.Size = palette.Size;
            colorMenu = dropDown;
            dropDown.Show(anchor, new Point(anchor.Width - palette.Width, anchor.Height + 6));
        }

        private void PickCustomColor(string deviceId)
        {
            using (var dialog = new ColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = GetDeviceColor(deviceId)
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    var c = dialog.Color;
                    var hex = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
                    context.ApplyDeviceMark(deviceId, hex);
                }
            }
        }

        private static string GetColorDisplayName(string colorName)
        {
            switch (colorName)
            {
                case "Blue": return "\u84dd\u8272";
                case "Cyan": return "\u9752\u8272";
                case "Teal": return "\u84dd\u7eff";
                case "Green": return "\u7eff\u8272";
                case "Yellow": return "\u9ec4\u8272";
                case "Orange": return "\u6a59\u8272";
                case "Red": return "\u7ea2\u8272";
                case "Pink": return "\u7c89\u8272";
                case "Purple": return "\u7d2b\u8272";
                case "Slate": return "\u94f6\u7070";
                default: return colorName;
            }
        }

        private string GetDeviceMark(string deviceId)
        {
            var mark = context.Config.Marks.FirstOrDefault(m => string.Equals(m.DeviceId, deviceId, StringComparison.Ordinal));
            if (mark == null)
            {
                var device = context.Devices.FirstOrDefault(d => string.Equals(d.Id, deviceId, StringComparison.Ordinal));
                if (device != null)
                {
                    mark = context.Config.Marks.FirstOrDefault(m => string.Equals(m.DeviceName, device.Name, StringComparison.Ordinal));
                }
            }

            return mark == null ? null : mark.ColorName;
        }

        private Color GetDeviceColor(string deviceId)
        {
            var mark = GetDeviceMark(deviceId);
            Color color;
            return context.TryResolveColor(mark, out color) ? color : Color.FromArgb(120, 120, 120);
        }

        private static string GuessDeviceKind(string name)
        {
            if (name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("\u8033", StringComparison.OrdinalIgnoreCase) >= 0) return "\u8033\u673a";
            if (name.IndexOf("speaker", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("\u626c\u58f0\u5668", StringComparison.OrdinalIgnoreCase) >= 0) return "\u626c\u58f0\u5668";
            return "\u64ad\u653e\u8bbe\u5907";
        }

        private void HotkeyBoxOnKeyDown(object sender, KeyEventArgs e)
        {
            if (!editingHotkey)
            {
                return;
            }

            e.SuppressKeyPress = true;

            var key = e.KeyCode;
            if (key == Keys.ControlKey || key == Keys.Menu || key == Keys.ShiftKey || key == Keys.LWin || key == Keys.RWin) return;

            uint modifiers = 0;
            if (e.Control) modifiers |= HotkeyWindow.ModControl;
            if (e.Alt) modifiers |= HotkeyWindow.ModAlt;
            if (e.Shift) modifiers |= HotkeyWindow.ModShift;

            var ok = key == Keys.Escape || context.UpdateHotkey(modifiers, (uint)key, editingInputHotkey);
            editingHotkey = false;
            RefreshHotkeyText();
            if (!ok)
            {
                MessageBox.Show(this, "\u8fd9\u4e2a\u5feb\u6377\u952e\u6ce8\u518c\u5931\u8d25\uff0c\u53ef\u80fd\u5df2\u88ab\u5176\u4ed6\u7a0b\u5e8f\u5360\u7528\u3002", "AudioTray", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RefreshHotkeyText()
        {
            var config = context.Config;
            hotkeyBox.Text = context.IsHotkeyRegistered(false)
                ? TrayAppContext.FormatHotkey(config.HotkeyModifiers, config.HotkeyKey) : "未注册";
            inputHotkeyBox.Text = context.IsHotkeyRegistered(true)
                ? TrayAppContext.FormatHotkey(config.InputHotkeyModifiers, config.InputHotkeyKey) : "未注册";
        }

        private void StartHotkeyEdit(bool input)
        {
            RefreshHotkeyText();
            editingHotkey = true;
            editingInputHotkey = input;
            (input ? inputHotkeyBox : hotkeyBox).Text = "请按下快捷键…";
            Focus();
        }

        private void ResizeDeviceRows()
        {
            foreach (Control control in deviceList.Controls)
            {
                control.Width = GetRowWidth(deviceList);
            }
        }

        private void ResizeSettingsRows()
        {
            if (settingsList == null) return;

            foreach (Control control in settingsList.Controls)
            {
                control.Width = GetRowWidth(settingsList);
            }
        }

        private int GetRowWidth(FlowLayoutPanel container)
        {
            // ClientSize already excludes the visible scrollbar.
            return Math.Max(1, container.ClientSize.Width - container.Padding.Horizontal - 2);
        }

        private void ScheduleDeviceRowResize()
        {
            if (IsDisposed) return;
            if (!IsHandleCreated)
            {
                ResizeDeviceRows();
                return;
            }
            if (deviceResizePending) return;
            deviceResizePending = true;
            BeginInvoke((MethodInvoker)delegate
            {
                deviceResizePending = false;
                if (!IsDisposed) ResizeDeviceRows();
            });
        }

        private void ScheduleSettingsRowResize()
        {
            if (IsDisposed || settingsList == null) return;
            if (!IsHandleCreated)
            {
                ResizeSettingsRows();
                return;
            }
            if (settingsResizePending) return;
            settingsResizePending = true;
            BeginInvoke((MethodInvoker)delegate
            {
                settingsResizePending = false;
                if (!IsDisposed) ResizeSettingsRows();
            });
        }

        private void ClearDeviceRows()
        {
            while (deviceList.Controls.Count > 0)
            {
                var row = deviceList.Controls[0];
                deviceList.Controls.RemoveAt(0);
                row.Dispose();
            }
        }

        private void ClearSettingsRows()
        {
            while (settingsList.Controls.Count > 0)
            {
                var row = settingsList.Controls[0];
                if (hotkeyBox.Parent == row) row.Controls.Remove(hotkeyBox);
                if (editHotkeyButton.Parent == row) row.Controls.Remove(editHotkeyButton);
                if (inputHotkeyBox.Parent == row) row.Controls.Remove(inputHotkeyBox);
                if (editInputHotkeyButton.Parent == row) row.Controls.Remove(editInputHotkeyButton);
                settingsList.Controls.RemoveAt(0);
                row.Dispose();
            }
        }

        private static void AttachRowPointerTracking(DeviceRowPanel row, Control child)
        {
            row.TrackChildPointer(child);
        }

        private Label MakeFieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(173, 173, 173),
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point),
                Tag = "secondary"
            };
        }

        private TextBox MakeTextBox()
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(44, 44, 44),
                ForeColor = Color.FromArgb(245, 245, 245),
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point),
                Margin = new Padding(0, 6, 10, 6)
            };
        }

        private Label MakeHotkeyDisplay()
        {
            return new RoundedLabel
            {
                Dock = DockStyle.None,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(44, 44, 44),
                ForeColor = Color.FromArgb(245, 245, 245),
                Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point),
                Margin = new Padding(0),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 12, 0),
                SurfaceColor = Color.FromArgb(44, 44, 44),
                BorderColor = Color.FromArgb(62, 62, 62),
                TextColor = Color.FromArgb(245, 245, 245)
            };
        }

        private Button MakeButton(string text, float fontSize)
        {
            var button = new RoundedButton
            {
                Text = text,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(48, 48, 48),
                ForeColor = Color.FromArgb(245, 245, 245),
                Margin = new Padding(0, 5, 4, 5),
                Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point),
                SurfaceColor = Color.FromArgb(48, 48, 48),
                HoverColor = Color.FromArgb(57, 57, 57),
                BorderColor = Color.FromArgb(62, 62, 62),
                TextColor = Color.FromArgb(245, 245, 245)
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.BorderColor = Color.FromArgb(62, 62, 62);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(57, 57, 57);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(57, 57, 57);
            return button;
        }
    }

    internal sealed class RoundedLabel : Label
    {
        public Color SurfaceColor { get; set; }
        public Color BorderColor { get; set; }
        public Color TextColor { get; set; }

        public RoundedLabel()
        {
            DoubleBuffered = true;
            SurfaceColor = Color.FromArgb(44, 44, 44);
            BorderColor = Color.FromArgb(62, 62, 62);
            TextColor = Color.FromArgb(245, 245, 245);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var parentColor = Parent == null ? BackColor : Parent.BackColor;
            e.Graphics.Clear(parentColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiDrawing.RoundedRectangle(rect, 7))
            using (var surface = new SolidBrush(SurfaceColor))
            using (var border = new Pen(BorderColor, 1))
            {
                e.Graphics.FillPath(surface, path);
                e.Graphics.DrawPath(border, path);
            }

            var textRect = new Rectangle(Padding.Left, 0, Math.Max(0, Width - Padding.Left - Padding.Right), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textRect, TextColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class MultilineCenterLabel : Label
    {
        public Color TextColor { get; set; }

        public MultilineCenterLabel()
        {
            DoubleBuffered = true;
            TextColor = Color.FromArgb(245, 245, 245);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var parentColor = Parent == null ? BackColor : Parent.BackColor;
            e.Graphics.Clear(parentColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var singleLineFlags = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var measuredSingleLine = TextRenderer.MeasureText(e.Graphics, Text, Font, new Size(int.MaxValue, Height), singleLineFlags);
            var wraps = measuredSingleLine.Width > Width && Height >= Font.Height * 2;
            var flags = wraps
                ? TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding
                : singleLineFlags;
            var proposed = wraps ? new Size(Math.Max(1, Width), Math.Max(1, Height)) : new Size(Math.Max(1, Width), Height);
            var measured = TextRenderer.MeasureText(e.Graphics, Text, Font, proposed, flags);
            var y = Math.Max(0, (Height - measured.Height) / 2);
            var rect = new Rectangle(0, y, Width, Height - y);
            TextRenderer.DrawText(e.Graphics, Text, Font, rect, TextColor, flags);
        }
    }

    internal class RoundedButton : Button
    {
        private bool hovered;
        private bool pressed;

        public Color SurfaceColor { get; set; }
        public Color HoverColor { get; set; }
        public Color BorderColor { get; set; }
        public Color TextColor { get; set; }

        public RoundedButton()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SurfaceColor = Color.FromArgb(48, 48, 48);
            HoverColor = Color.FromArgb(57, 57, 57);
            BorderColor = Color.FromArgb(62, 62, 62);
            TextColor = Color.FromArgb(245, 245, 245);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var fill = hovered || pressed ? HoverColor : SurfaceColor;
            var textOffset = pressed ? 1 : 0;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiDrawing.RoundedRectangle(rect, 7))
            using (var brush = new SolidBrush(fill))
            using (var border = new Pen(BorderColor, 1))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(border, path);
            }

            if (Focused)
            {
                ControlPaint.DrawFocusRectangle(e.Graphics, rect, TextColor, fill);
            }

            var textRect = new Rectangle(textOffset, textOffset, Width, Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textRect, TextColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            var parentColor = Parent == null ? BackColor : Parent.BackColor;
            pevent.Graphics.Clear(parentColor);
        }
    }

    internal enum FlyoutToolbarIcon
    {
        Refresh,
        Settings
    }

    internal sealed class FlyoutToolbarButton : Control
    {
        private readonly FlyoutToolbarIcon iconKind;
        private bool hovered;
        private bool pressed;
        private Color surfaceColor = Color.White;
        private Color hoverColor = Color.FromArgb(240, 240, 243);
        private Color borderColor = Color.FromArgb(223, 223, 228);
        private Color textColor = Color.FromArgb(28, 28, 30);

        public FlyoutToolbarButton(string text, FlyoutToolbarIcon iconKind)
        {
            Text = text;
            this.iconKind = iconKind;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = text;
            Font = new Font("Microsoft YaHei UI", Dpi.Sf(11.5F), FontStyle.Regular, GraphicsUnit.Pixel);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void ApplyTheme(bool dark)
        {
            surfaceColor = dark ? Color.FromArgb(45, 45, 49) : Color.White;
            hoverColor = dark ? Color.FromArgb(56, 56, 61) : Color.FromArgb(240, 240, 244);
            borderColor = dark ? Color.FromArgb(62, 62, 68) : Color.FromArgb(223, 223, 228);
            textColor = dark ? Color.FromArgb(242, 242, 244) : Color.FromArgb(28, 28, 30);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            var bg = hovered || pressed ? hoverColor : surfaceColor;
            using (var path = UiDrawing.RoundedRectangle(rect, Dpi.S(6)))
            using (var brush = new SolidBrush(bg))
            using (var pen = new Pen(borderColor, 1))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            var textFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            var textSize = TextRenderer.MeasureText(g, Text, Font, Size.Empty, textFlags);
            var iconSize = Dpi.S(13);
            var gap = Dpi.S(6);
            var totalW = iconSize + gap + textSize.Width;
            var startX = (Width - totalW) / 2;
            var offsetY = pressed ? 1 : 0;

            var cx = startX + iconSize / 2f;
            var cy = Height / 2f + offsetY;
            var s = Dpi.Scale;
            using (var iconPen = new Pen(textColor, Math.Max(1.2f, 1.25f * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (iconKind == FlyoutToolbarIcon.Refresh)
                {
                    var r = 4.8f * s;
                    g.DrawArc(iconPen, cx - r, cy - r, r * 2f, r * 2f, -45, 295);
                    var tipX = cx + r * 0.72f;
                    var tipY = cy - r * 0.72f;
                    g.DrawLines(iconPen, new[]
                    {
                        new PointF(tipX - 2.6f * s, tipY - 0.5f * s),
                        new PointF(tipX + 0.5f * s, tipY + 0.3f * s),
                        new PointF(tipX + 0.3f * s, tipY - 2.8f * s)
                    });
                }
                else
                {
                    var points = new PointF[24];
                    for (var i = 0; i < points.Length; i++)
                    {
                        var angle = (i + 0.5) * Math.PI / 12.0;
                        var radius = (i % 4 == 0 || i % 4 == 3) ? 4.0 * s : 5.6 * s;
                        points[i] = new PointF(cx + (float)(radius * Math.Cos(angle)), cy + (float)(radius * Math.Sin(angle)));
                    }
                    g.DrawPolygon(iconPen, points);
                    g.DrawEllipse(iconPen, cx - 1.9f * s, cy - 1.9f * s, 3.8f * s, 3.8f * s);
                }
            }

            var textRect = new Rectangle(startX + iconSize + gap, (Height - textSize.Height) / 2 + offsetY, textSize.Width + 2, textSize.Height);
            TextRenderer.DrawText(g, Text, Font, textRect, textColor, textFlags);
        }
    }

    internal sealed class TopTabBar : Control
    {
        private int selectedIndex;
        private int hoverIndex = -1;
        private readonly string[] labels;
        private Font flyoutTabFont;
        private Font flyoutActiveFont;
        private float cachedFontScale;

        public event EventHandler SelectedIndexChanged;
        public bool FlyoutStyle { get; set; }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                var next = Math.Max(0, Math.Min(labels.Length - 1, value));
                if (selectedIndex == next)
                {
                    return;
                }

                selectedIndex = next;
                Invalidate();
                if (SelectedIndexChanged != null)
                {
                    SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        public Color TextColor { get; set; }
        public Color ActiveTextColor { get; set; }
        public Color ActiveColor { get; set; }
        public Color ActiveBorderColor { get; set; }
        public Color AccentColor { get; set; }
        public Color HoverColor { get; set; }
        public Color TrackColor { get; set; }
        public Color BorderColor { get; set; }

        private int EffectiveInset { get { return FlyoutStyle ? Dpi.S(3) : 4; } }

        public TopTabBar(bool audioOnly = false)
        {
            labels = audioOnly ? new[] { "输出", "输入", "混音" } : new[] { "输出", "输入", "混音", "设置" };
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PageTabList;
            TextColor = Color.FromArgb(173, 173, 173);
            ActiveTextColor = Color.FromArgb(245, 245, 245);
            ActiveColor = Color.FromArgb(57, 57, 57);
            HoverColor = Color.FromArgb(48, 48, 48);
            TrackColor = Color.FromArgb(43, 43, 43);
            BorderColor = Color.FromArgb(62, 62, 62);
            Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Home || key == Keys.End || key == Keys.Space || key == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var index = GetIndexAt(e.Location);
            if (index >= 0)
            {
                Focus();
                SelectedIndex = index;
            }
            base.OnMouseClick(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var next = GetIndexAt(e.Location);
            if (next != hoverIndex)
            {
                hoverIndex = next;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                SelectedIndex += e.KeyCode == Keys.Left ? -1 : 1;
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
            {
                SelectedIndex = e.KeyCode == Keys.Home ? 0 : labels.Length - 1;
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (Width < 100 || Height < 20) return;
            var group = new Rectangle(0, 0, Width - 1, Height - 1);
            var outerRadius = FlyoutStyle ? Dpi.S(6) : 10;
            using (var path = UiDrawing.RoundedRectangle(group, outerRadius))
            using (var track = new SolidBrush(TrackColor))
            using (var border = new Pen(BorderColor, 1))
            {
                e.Graphics.FillPath(track, path);
                e.Graphics.DrawPath(border, path);
            }

            for (var i = 0; i < labels.Length; i++)
            {
                var rect = GetTabBounds(i);
                var active = i == selectedIndex;
                if (active || i == hoverIndex)
                {
                    var chip = FlyoutStyle ? Rectangle.Inflate(rect, -Dpi.S(1), 0) : Rectangle.Inflate(rect, -2, 0);
                    var chipRect = new Rectangle(chip.X, chip.Y, Math.Max(1, chip.Width - 1), Math.Max(1, chip.Height - 1));
                    var chipRadius = FlyoutStyle ? Dpi.S(4) : 7;
                    using (var path = UiDrawing.RoundedRectangle(chipRect, chipRadius))
                    using (var brush = new SolidBrush(active ? ActiveColor : HoverColor))
                    {
                        e.Graphics.FillPath(brush, path);
                        if (active && FlyoutStyle && !ActiveBorderColor.IsEmpty)
                        {
                            using (var chipBorder = new Pen(ActiveBorderColor, 1))
                                e.Graphics.DrawPath(chipBorder, path);
                        }
                    }
                }

                if (active && !AccentColor.IsEmpty)
                {
                    var barW = FlyoutStyle ? Dpi.S(24) : 30;
                    var barH = FlyoutStyle ? Math.Max(2, Dpi.S(2.5f)) : 3;
                    var barBottom = FlyoutStyle ? Dpi.S(3) : 5;
                    var marker = new Rectangle(rect.Left + (rect.Width - barW) / 2, rect.Bottom - barBottom - barH, barW, barH);
                    using (var path = UiDrawing.RoundedRectangle(marker, Math.Max(1, barH / 2)))
                    using (var brush = new SolidBrush(AccentColor)) e.Graphics.FillPath(brush, path);
                    rect.Offset(0, FlyoutStyle ? -Dpi.S(2) : -2);
                }

                if (FlyoutStyle && (flyoutTabFont == null || Math.Abs(cachedFontScale - Dpi.Scale) > 0.01f))
                {
                    if (flyoutTabFont != null) flyoutTabFont.Dispose();
                    if (flyoutActiveFont != null) flyoutActiveFont.Dispose();
                    cachedFontScale = Dpi.Scale;
                    flyoutTabFont = new Font("Microsoft YaHei UI", Dpi.Sf(11.5F), FontStyle.Regular, GraphicsUnit.Pixel);
                    flyoutActiveFont = new Font("Microsoft YaHei UI", Dpi.Sf(11.5F), FontStyle.Bold, GraphicsUnit.Pixel);
                }

                var labelFont = FlyoutStyle ? (active ? flyoutActiveFont : flyoutTabFont) : Font;
                TextRenderer.DrawText(
                    e.Graphics,
                    labels[i],
                    labelFont,
                    rect,
                    active ? ActiveTextColor : TextColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }

        private int GetIndexAt(Point point)
        {
            for (var index = 0; index < labels.Length; index++)
            {
                if (GetTabBounds(index).Contains(point)) return index;
            }
            return -1;
        }

        private Rectangle GetTabBounds(int index)
        {
            var inset = EffectiveInset;
            var width = Math.Max(0, Width - 2 * inset);
            var left = inset + width * index / labels.Length;
            var right = inset + width * (index + 1) / labels.Length;
            return Rectangle.FromLTRB(left, inset, right, Math.Max(inset, Height - inset));
        }
    }

    internal class DeviceRowPanel : Panel
    {
        private bool isCurrent;
        private bool pointerOver;
        private readonly Dictionary<Control, EventHandler[]> pointerHandlers = new Dictionary<Control, EventHandler[]>();

        public bool IsCurrent
        {
            get { return isCurrent; }
            set
            {
                if (IsDisposed || Disposing) return;
                if (isCurrent == value) return;
                isCurrent = value;
                UpdateSurfaceColor();
            }
        }
        public Color BorderColor { get; set; }
        public Color CurrentBorderColor { get; set; }
        public Color SurfaceColor { get; set; }
        public Color CurrentSurfaceColor { get; set; }
        public Color HoverColor { get; set; }
        public bool CompactList { get; set; }
        public bool ShowCurrentIndicator { get; set; }
        public Color IndicatorColor { get; set; }

        public DeviceRowPanel()
        {
            DoubleBuffered = true;
            BorderColor = Color.FromArgb(62, 62, 62);
            CurrentBorderColor = Color.FromArgb(104, 104, 104);
            SurfaceColor = Color.FromArgb(48, 48, 48);
            CurrentSurfaceColor = Color.FromArgb(52, 52, 52);
            HoverColor = Color.FromArgb(57, 57, 57);
            UpdateSurfaceColor();
        }

        public void SetCurrentState(bool current)
        {
            if (IsDisposed || Disposing) return;
            IsCurrent = current;
            if (ShowCurrentIndicator) AccessibleDescription = current ? "当前默认设备" : "点击切换设备";
            Invalidate();
        }

        public void SetPointerOver(bool over)
        {
            if (IsDisposed || Disposing) return;
            if (pointerOver == over) return;
            pointerOver = over;
            UpdateSurfaceColor();
        }

        public void UpdatePointerState()
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            var point = PointToClient(Cursor.Position);
            SetPointerOver(ClientRectangle.Contains(point));
        }

        public void UpdateSurfaceColor()
        {
            if (IsDisposed || Disposing) return;
            BackColor = pointerOver ? HoverColor : (isCurrent ? CurrentSurfaceColor : SurfaceColor);
            foreach (Control child in Controls)
            {
                child.BackColor = BackColor;
            }
            Invalidate();
        }

        public void TrackChildPointer(Control child)
        {
            if (IsDisposed || Disposing || child == null || child.IsDisposed || pointerHandlers.ContainsKey(child)) return;
            EventHandler enter = delegate
            {
                if (child.Parent == this) SetPointerOver(true);
            };
            EventHandler leave = delegate
            {
                if (child.Parent == this) UpdatePointerState();
            };
            pointerHandlers.Add(child, new[] { enter, leave });
            child.MouseEnter += enter;
            child.MouseLeave += leave;
        }

        private void UntrackChildPointer(Control child)
        {
            EventHandler[] handlers;
            if (!pointerHandlers.TryGetValue(child, out handlers)) return;
            child.MouseEnter -= handlers[0];
            child.MouseLeave -= handlers[1];
            pointerHandlers.Remove(child);
        }

        protected override void OnControlRemoved(ControlEventArgs e)
        {
            // Shared hotkey controls move to a new row; detach before that row is created.
            UntrackChildPointer(e.Control);
            base.OnControlRemoved(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var child in new List<Control>(pointerHandlers.Keys)) UntrackChildPointer(child);
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            SetPointerOver(true);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            UpdatePointerState();
            base.OnMouseLeave(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var parentColor = Parent == null ? BackColor : Parent.BackColor;
            e.Graphics.Clear(parentColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 24 || Height < 20) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            var radius = CompactList ? Dpi.S(7) : 8;
            using (var path = UiDrawing.RoundedRectangle(rect, radius))
            using (var brush = new SolidBrush(BackColor))
            using (var border = new Pen(!CompactList && (IsCurrent || pointerOver) ? CurrentBorderColor : BorderColor))
            {
                if (!CompactList || IsCurrent || pointerOver) e.Graphics.FillPath(brush, path);
                if (!CompactList) e.Graphics.DrawPath(border, path);
            }

            if (IsCurrent && ShowCurrentIndicator)
            {
                var s = CompactList ? Dpi.Scale : 1f;
                var x = CompactList ? Width - Dpi.S(14) : Width - 27;
                var y = Height / 2;
                using (var pen = new Pen(IndicatorColor, Math.Max(1.6f, 1.7f * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    e.Graphics.DrawLines(pen, new[]
                    {
                        new PointF(x - 4.2f * s, y + 0.2f * s),
                        new PointF(x - 1.2f * s, y + 3.2f * s),
                        new PointF(x + 4.8f * s, y - 3.6f * s)
                    });
            }

            base.OnPaint(e);
        }
    }

    internal sealed class CheckTile : Control
    {
        private bool isChecked;
        private bool hovered;
        private bool switchStyle;

        public event EventHandler CheckedChanged;
        public Color CheckedColor { get; set; }
        public Color UncheckedColor { get; set; }
        public Color BorderColor { get; set; }
        public Color MarkColor { get; set; }
        public Color SwitchKnobColor { get; set; }
        public Color FocusColor { get; set; }
        public Color HoverColor { get; set; }
        public bool CompactBox { get; set; }
        public bool SwitchStyle
        {
            get { return switchStyle; }
            set
            {
                if (switchStyle == value) return;
                switchStyle = value;
                Invalidate();
            }
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value)
                {
                    return;
                }

                isChecked = value;
                Invalidate();
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
                if (CheckedChanged != null)
                {
                    CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public CheckTile()
        {
            BackColor = Color.FromArgb(48, 48, 48);
            AccessibleRole = AccessibleRole.CheckButton;
            TabStop = true;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            CheckedColor = Color.FromArgb(112, 112, 112);
            UncheckedColor = Color.FromArgb(44, 44, 44);
            BorderColor = Color.FromArgb(112, 112, 112);
            MarkColor = Color.FromArgb(245, 245, 245);
            SwitchKnobColor = Color.FromArgb(250, 250, 250);
            FocusColor = Color.FromArgb(173, 173, 173);
            HoverColor = Color.FromArgb(57, 57, 57);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new CheckTileAccessibleObject(this);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var parentColor = Parent == null ? BackColor : Parent.BackColor;
            e.Graphics.Clear(parentColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (SwitchStyle)
            {
                var height = Math.Min(24, Math.Max(12, Height - 4));
                var width = Math.Min(42, Math.Max(height * 2 - 4, Width - 2));
                var track = new Rectangle((Width - width) / 2, (Height - height) / 2, width, height);
                var trackColor = Checked ? CheckedColor : (hovered ? HoverColor : UncheckedColor);
                using (var path = UiDrawing.RoundedRectangle(track, height / 2))
                using (var brush = new SolidBrush(trackColor))
                using (var border = new Pen(BorderColor, 1))
                {
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.DrawPath(border, path);
                }

                var knobSize = Math.Max(8, height - 6);
                var knobX = Checked ? track.Right - knobSize - 3 : track.Left + 3;
                var knob = new Rectangle(knobX, track.Top + (height - knobSize) / 2, knobSize, knobSize);
                using (var knobPath = UiDrawing.RoundedRectangle(knob, knobSize / 2))
                using (var knobBrush = new SolidBrush(SwitchKnobColor))
                {
                    e.Graphics.FillPath(knobBrush, knobPath);
                }
            }
            else
            {
                var side = CompactBox
                    ? Math.Min(Dpi.S(15), Math.Min(Width - 2, Height - 2))
                    : Math.Min(24, Math.Min(Width - 4, Height - 4));
                if (side < 4) return;
                var box = new Rectangle((Width - side) / 2, (Height - side) / 2, side, side);
                var fill = Checked ? CheckedColor : (hovered ? HoverColor : UncheckedColor);
                var borderStroke = CompactBox ? Math.Max(1.1f, 1.15f * Dpi.Scale) : 1.3F;
                var penColor = Checked && CompactBox ? CheckedColor : BorderColor;
                using (var brush = new SolidBrush(fill))
                using (var pen = new Pen(penColor, borderStroke))
                using (var path = UiDrawing.RoundedRectangle(box, CompactBox ? Dpi.S(4) : Math.Min(5, side / 3)))
                {
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.DrawPath(pen, path);
                    if (Checked)
                    {
                        using (var markPen = new Pen(MarkColor, CompactBox ? Math.Max(1.4f, 1.5f * Dpi.Scale) : Math.Max(1.6F, side / 9F)))
                        {
                            markPen.StartCap = LineCap.Round;
                            markPen.EndCap = LineCap.Round;
                            markPen.LineJoin = LineJoin.Round;
                            e.Graphics.DrawLines(markPen, new[]
                            {
                                new PointF(box.Left + side * 0.24f, box.Top + side * 0.52f),
                                new PointF(box.Left + side * 0.43f, box.Top + side * 0.72f),
                                new PointF(box.Left + side * 0.77f, box.Top + side * 0.30f)
                            });
                        }
                    }
                }
            }

            if (Focused)
            {
                var focus = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var pen = new Pen(FocusColor, 1))
                {
                    pen.DashStyle = DashStyle.Dot;
                    e.Graphics.DrawRectangle(pen, focus);
                }
            }
        }

        private sealed class CheckTileAccessibleObject : Control.ControlAccessibleObject
        {
            private readonly CheckTile owner;

            public CheckTileAccessibleObject(CheckTile owner) : base(owner)
            {
                this.owner = owner;
            }

            public override AccessibleRole Role
            {
                get { return AccessibleRole.CheckButton; }
            }

            public override AccessibleStates State
            {
                get
                {
                    var state = base.State;
                    if (owner.Checked) state |= AccessibleStates.Checked;
                    return state;
                }
            }

            public override string DefaultAction
            {
                get { return "Toggle"; }
            }

            public override void DoDefaultAction()
            {
                owner.Checked = !owner.Checked;
            }
        }

    }

    internal sealed class ColorDotButton : Control
    {
        private readonly ToolTip toolTip = new ToolTip();
        private bool hovered;
        public Color DotColor { get; set; }
        public Color SurfaceColor { get; set; }
        public Color BorderColor { get; set; }
        public Color HoverColor { get; set; }
        public bool Compact { get; set; }
        public string ToolTipText { get { return toolTip.GetToolTip(this); } set { toolTip.SetToolTip(this, value); } }
        public ColorDotButton()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            BackColor = Color.FromArgb(48, 48, 48);
            SurfaceColor = Color.FromArgb(44, 44, 44);
            BorderColor = Color.FromArgb(62, 62, 62);
            HoverColor = Color.FromArgb(57, 57, 57);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (hovered || Focused)
            {
                var halo = new Rectangle(1, 1, Width - 3, Height - 3);
                using (var haloBrush = new SolidBrush(HoverColor))
                {
                    e.Graphics.FillEllipse(haloBrush, halo);
                }
            }
            var dotSize = Compact ? Dpi.S(9) : Math.Max(12, Math.Min(16, Math.Min(Width, Height) - 18));
            var dotRect = new Rectangle((Width - dotSize) / 2, (Height - dotSize) / 2, dotSize, dotSize);
            using (var dotBrush = new SolidBrush(DotColor))
            {
                e.Graphics.FillEllipse(dotBrush, dotRect);
            }
            if (Focused)
            {
                using (var focus = new Pen(BorderColor, 1))
                {
                    focus.DashStyle = DashStyle.Dot;
                    e.Graphics.DrawEllipse(focus, new Rectangle(2, 2, Width - 5, Height - 5));
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) toolTip.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class ColorChoice
    {
        public readonly string Name;
        public readonly string DisplayName;
        public readonly Color Color;

        public ColorChoice(string name, string displayName, Color color)
        {
            Name = name;
            DisplayName = displayName;
            Color = color;
        }
    }

    internal sealed class ColorSelectedEventArgs : EventArgs
    {
        public string ColorName { get; private set; }

        public ColorSelectedEventArgs(string colorName)
        {
            ColorName = colorName;
        }
    }

    internal sealed class ColorPalettePanel : Control
    {
        internal const string CustomChoiceKey = "__custom__";
        private const int Columns = 5;
        private const int CellSize = 36;
        private const int GridLeft = 18;
        private const int GridTop = 14;
        private static readonly Font PaletteFont = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private readonly IList<ColorChoice> presetChoices;
        private readonly string selectedName;
        private readonly bool dark;
        private int hoverTarget = -1; // 0..N-1 = preset dot, -2 = clear ("无"), -3 = custom color picker

        public event EventHandler<ColorSelectedEventArgs> ColorSelected;

        public ColorPalettePanel(IList<ColorChoice> choices, string selectedName, bool dark)
        {
            presetChoices = choices.Where(c => c.Name != null).ToList();
            this.selectedName = selectedName;
            this.dark = dark;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Font = PaletteFont;
            BackColor = dark ? Color.FromArgb(44, 44, 46) : Color.FromArgb(250, 250, 252);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        private Rectangle GetDotCellRect(int index)
        {
            var col = index % Columns;
            var row = index / Columns;
            return new Rectangle(GridLeft + col * CellSize, GridTop + row * CellSize, CellSize, CellSize);
        }

        private Rectangle GetActionRect(int actionIndex)
        {
            var rows = Math.Max(1, (presetChoices.Count + Columns - 1) / Columns);
            var top = GridTop + rows * CellSize + 10 + actionIndex * 34;
            return new Rectangle(10, top, Width - 20, 30);
        }

        private int HitTest(Point point)
        {
            for (var i = 0; i < presetChoices.Count; i++)
            {
                if (GetDotCellRect(i).Contains(point)) return i;
            }
            if (GetActionRect(0).Contains(point)) return -2;
            if (GetActionRect(1).Contains(point)) return -3;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var next = HitTest(e.Location);
            if (hoverTarget != next)
            {
                hoverTarget = next;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverTarget = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var hit = HitTest(e.Location);
            if (ColorSelected != null)
            {
                if (hit >= 0 && hit < presetChoices.Count)
                    ColorSelected(this, new ColorSelectedEventArgs(presetChoices[hit].Name));
                else if (hit == -2)
                    ColorSelected(this, new ColorSelectedEventArgs(null));
                else if (hit == -3)
                    ColorSelected(this, new ColorSelectedEventArgs(CustomChoiceKey));
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Transparent);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var surface = dark ? Color.FromArgb(44, 44, 46) : Color.FromArgb(250, 250, 252);
            var borderColor = dark ? Color.FromArgb(64, 64, 68) : Color.FromArgb(214, 214, 220);
            var textColor = dark ? Color.FromArgb(242, 242, 244) : Color.FromArgb(30, 30, 34);
            var mutedText = dark ? Color.FromArgb(165, 165, 172) : Color.FromArgb(105, 105, 112);
            var hover = dark ? Color.FromArgb(58, 58, 62) : Color.FromArgb(236, 236, 240);
            var ringColor = dark ? Color.FromArgb(230, 230, 235) : Color.FromArgb(45, 45, 50);

            using (var path = UiDrawing.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (var brush = new SolidBrush(surface))
            using (var border = new Pen(borderColor, 1))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(border, path);
            }

            // 5x2 circular swatch grid
            for (var i = 0; i < presetChoices.Count; i++)
            {
                var choice = presetChoices[i];
                var cell = GetDotCellRect(i);
                var isSelected = string.Equals(choice.Name, selectedName, StringComparison.OrdinalIgnoreCase);
                if (i == hoverTarget)
                {
                    using (var hb = new SolidBrush(hover))
                        e.Graphics.FillEllipse(hb, Rectangle.Inflate(cell, -3, -3));
                }
                var dotRect = new Rectangle(cell.Left + (cell.Width - 20) / 2, cell.Top + (cell.Height - 20) / 2, 20, 20);
                using (var dotBrush = new SolidBrush(choice.Color))
                {
                    e.Graphics.FillEllipse(dotBrush, dotRect);
                }
                if (isSelected)
                {
                    using (var rp = new Pen(ringColor, 1.8f))
                        e.Graphics.DrawEllipse(rp, Rectangle.Inflate(dotRect, 3, 3));
                }
            }

            var dividerY = GetActionRect(0).Top - 6;
            using (var sep = new Pen(borderColor, 1))
                e.Graphics.DrawLine(sep, 12, dividerY, Width - 12, dividerY);

            // Action 0: 无颜色
            var clearRect = GetActionRect(0);
            var clearSelected = string.IsNullOrWhiteSpace(selectedName);
            if (hoverTarget == -2 || clearSelected)
            {
                using (var p = UiDrawing.RoundedRectangle(clearRect, 6))
                using (var b = new SolidBrush(hover)) e.Graphics.FillPath(b, p);
            }
            var clearIcon = new Rectangle(clearRect.Left + 10, clearRect.Top + 8, 14, 14);
            using (var pen = new Pen(mutedText, 1.5f))
            {
                e.Graphics.DrawEllipse(pen, clearIcon);
                e.Graphics.DrawLine(pen, clearIcon.Left + 3, clearIcon.Bottom - 3, clearIcon.Right - 3, clearIcon.Top + 3);
            }
            TextRenderer.DrawText(e.Graphics, "无颜色标记", Font, new Rectangle(clearRect.Left + 32, clearRect.Top, clearRect.Width - 36, clearRect.Height), mutedText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            // Action 1: 自定义颜色…
            var customRect = GetActionRect(1);
            var isCustom = !string.IsNullOrWhiteSpace(selectedName) && selectedName.StartsWith("#", StringComparison.Ordinal);
            if (hoverTarget == -3 || isCustom)
            {
                using (var p = UiDrawing.RoundedRectangle(customRect, 6))
                using (var b = new SolidBrush(hover)) e.Graphics.FillPath(b, p);
            }
            var customIcon = new Rectangle(customRect.Left + 10, customRect.Top + 8, 14, 14);
            if (isCustom)
            {
                try
                {
                    using (var cb = new SolidBrush(ColorTranslator.FromHtml(selectedName)))
                        e.Graphics.FillEllipse(cb, customIcon);
                }
                catch { }
            }
            else
            {
                using (var p1 = new SolidBrush(Color.FromArgb(59, 130, 246)))
                using (var p2 = new SolidBrush(Color.FromArgb(236, 72, 153)))
                using (var p3 = new SolidBrush(Color.FromArgb(34, 197, 94)))
                {
                    e.Graphics.FillPie(p1, customIcon, 0, 120);
                    e.Graphics.FillPie(p2, customIcon, 120, 120);
                    e.Graphics.FillPie(p3, customIcon, 240, 120);
                }
            }
            TextRenderer.DrawText(e.Graphics, isCustom ? "自定义颜色 (" + selectedName + ")" : "自定义颜色…", Font, new Rectangle(customRect.Left + 32, customRect.Top, customRect.Width - 36, customRect.Height), textColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ColorSwatchMenuItem : ToolStripMenuItem
    {
        public Color SwatchColor { get; private set; }

        public ColorSwatchMenuItem(string text, Color swatchColor) : base(text)
        {
            SwatchColor = swatchColor;
        }
    }

    internal sealed class MenuAppearance
    {
        private static readonly Font MenuFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point);
        public readonly Color Background;
        public readonly Color Hover;
        public readonly Color Border;
        public readonly Color Divider;
        public readonly Color Text;
        public readonly Color SecondaryText;
        private readonly float scale;

        public MenuAppearance(bool dark)
        {
            Background = dark ? Color.FromArgb(38, 38, 38) : Color.FromArgb(250, 250, 250);
            Hover = dark ? Color.FromArgb(57, 57, 57) : Color.FromArgb(232, 232, 232);
            Border = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(210, 210, 210);
            Divider = dark ? Color.FromArgb(57, 57, 57) : Color.FromArgb(225, 225, 225);
            Text = dark ? Color.FromArgb(245, 245, 245) : Color.FromArgb(32, 32, 32);
            SecondaryText = dark ? Color.FromArgb(173, 173, 173) : Color.FromArgb(103, 103, 103);
            using (var graphics = Graphics.FromHwnd(IntPtr.Zero))
            {
                // Shrink menu spacing and geometry with the font's change from 10 pt to 8 pt.
                scale = graphics.DpiX / 96F * 0.8F;
            }
        }

        public int Pixels(int value)
        {
            return (int)Math.Round(value * scale);
        }

        public void Apply(ToolStripDropDownMenu menu)
        {
            // Let WinForms initialize its DPI-dependent menu metrics before applying ours.
            var handle = menu.Handle;
            menu.SuspendLayout();
            menu.Font = MenuFont;
            menu.BackColor = Background;
            menu.ForeColor = Text;
            menu.Renderer = new ThemedMenuRenderer(this);
            menu.ShowCheckMargin = false;
            menu.ShowImageMargin = false;
            menu.ShowItemToolTips = true;
            menu.Padding = new Padding(Pixels(6), Pixels(7), Pixels(6), Pixels(7));

            // Device submenus fit their contents instead of inheriting the main menu's minimum width.
            var width = menu is ContextMenuStrip ? Pixels(260) : 0;
            foreach (ToolStripItem item in menu.Items)
            {
                if (item is ToolStripSeparator) continue;
                var itemWidth = TextRenderer.MeasureText(item.Text, MenuFont).Width + Pixels(64);
                if (item is ColorSwatchMenuItem) itemWidth += Pixels(22);
                var menuItem = item as ToolStripMenuItem;
                if (menuItem != null && !string.IsNullOrEmpty(menuItem.ShortcutKeyDisplayString))
                {
                    itemWidth += TextRenderer.MeasureText(menuItem.ShortcutKeyDisplayString, MenuFont).Width + Pixels(28);
                }
                width = Math.Max(width, itemWidth);
            }

            var maximumWidth = Math.Min(Pixels(480), Screen.FromPoint(Cursor.Position).WorkingArea.Width - Pixels(32));
            width = Math.Min(width, maximumWidth - menu.Padding.Horizontal);
            menu.MinimumSize = new Size(width + menu.Padding.Horizontal, 0);
            menu.MaximumSize = new Size(maximumWidth, 0);
            foreach (ToolStripItem item in menu.Items)
            {
                item.AutoSize = !(item is ToolStripSeparator);
                if (item is ToolStripSeparator) item.Size = new Size(width, Pixels(13));
                item.Margin = Padding.Empty;
                item.Padding = item is ToolStripSeparator ? Padding.Empty : new Padding(Pixels(30), Pixels(7), Pixels(item is ColorSwatchMenuItem ? 42 : 20), Pixels(7));
                item.BackColor = Background;
                item.ForeColor = Text;
                item.Font = MenuFont;
                item.ToolTipText = item.Text;
                var menuItem = item as ToolStripMenuItem;
                if (menuItem != null)
                {
                    // Keep native shortcut measurements; the renderer only changes their appearance.
                    menuItem.ShowShortcutKeys = true;
                    if (menuItem.HasDropDownItems)
                    {
                        Apply((ToolStripDropDownMenu)menuItem.DropDown);
                    }
                }
            }

            menu.SizeChanged += delegate { UpdateRegion(menu); };
            menu.ResumeLayout(true);
            UpdateRegion(menu);
        }

        private void UpdateRegion(ToolStrip menu)
        {
            if (menu.Width < Pixels(20) || menu.Height < Pixels(20)) return;
            var oldRegion = menu.Region;
            using (var path = UiDrawing.RoundedRectangle(new Rectangle(0, 0, menu.Width, menu.Height), Pixels(9)))
            {
                menu.Region = new Region(path);
            }
            if (oldRegion != null) oldRegion.Dispose();
        }
    }

    internal sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly MenuAppearance appearance;

        public ThemedMenuRenderer(MenuAppearance appearance) : base(new ThemedMenuColors(appearance.Background, appearance.Hover, appearance.Border))
        {
            this.appearance = appearance;
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var brush = new SolidBrush(appearance.Background))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (var brush = new SolidBrush(appearance.Background))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var inset = appearance.Pixels(6);
            var width = Math.Min(e.Item.Width, e.ToolStrip.Width - e.Item.Bounds.Left);
            var rect = new Rectangle(inset, appearance.Pixels(1), width - inset * 2, e.Item.Height - appearance.Pixels(2));
            if (e.Item.Enabled && e.Item.Selected)
            {
                using (var path = UiDrawing.RoundedRectangle(rect, appearance.Pixels(5)))
                using (var brush = new SolidBrush(appearance.Hover))
                {
                    var smoothing = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.SmoothingMode = smoothing;
                }
            }

            var item = e.Item as ToolStripMenuItem;
            var swatchItem = e.Item as ColorSwatchMenuItem;
            if (swatchItem != null)
            {
                var size = appearance.Pixels(10);
                var swatch = new Rectangle(width - appearance.Pixels(24) - size, (e.Item.Height - size) / 2, size, size);
                using (var path = UiDrawing.RoundedRectangle(swatch, appearance.Pixels(3)))
                using (var brush = new SolidBrush(swatchItem.SwatchColor))
                {
                    var smoothing = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.SmoothingMode = smoothing;
                }
            }
            if (item != null && item.Checked)
            {
                using (var pen = new Pen(e.Item.Enabled ? appearance.Text : appearance.SecondaryText, appearance.Pixels(2)))
                {
                    var x = appearance.Pixels(12);
                    var y = e.Item.Height / 2;
                    var smoothing = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    e.Graphics.DrawLines(pen, new[]
                    {
                        new Point(x, y),
                        new Point(x + appearance.Pixels(3), y + appearance.Pixels(3)),
                        new Point(x + appearance.Pixels(9), y - appearance.Pixels(4))
                    });
                    e.Graphics.SmoothingMode = smoothing;
                }
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Text != e.Item.Text) return;
            var item = e.Item as ToolStripMenuItem;
            var color = e.Item.Enabled ? appearance.Text : appearance.SecondaryText;
            var width = Math.Min(e.Item.Width, e.ToolStrip.Width - e.Item.Bounds.Left);
            var rect = new Rectangle(appearance.Pixels(34), 0, width - appearance.Pixels(58), e.Item.Height);
            if (item is ColorSwatchMenuItem) rect.Width -= appearance.Pixels(22);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (item != null && !string.IsNullOrEmpty(item.ShortcutKeyDisplayString))
            {
                var shortcutWidth = TextRenderer.MeasureText(e.Graphics, item.ShortcutKeyDisplayString, e.TextFont).Width;
                var shortcutRect = new Rectangle(rect.Right - shortcutWidth, 0, shortcutWidth, rect.Height);
                TextRenderer.DrawText(e.Graphics, item.ShortcutKeyDisplayString, e.TextFont, shortcutRect, appearance.SecondaryText, flags | TextFormatFlags.Right);
                rect.Width -= shortcutWidth + appearance.Pixels(28);
            }
            TextRenderer.DrawText(e.Graphics, e.Item.Text, e.TextFont, rect, color, flags | TextFormatFlags.Left);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            var width = Math.Min(e.Item.Width, e.Item.Owner.Width - e.Item.Bounds.Left);
            var x = width - appearance.Pixels(13);
            var y = e.Item.Height / 2;
            using (var pen = new Pen(appearance.SecondaryText, Math.Max(1F, appearance.Pixels(1))))
            {
                var smoothing = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawLines(pen, new[]
                {
                    new Point(x - appearance.Pixels(3), y - appearance.Pixels(4)),
                    new Point(x + appearance.Pixels(1), y),
                    new Point(x - appearance.Pixels(3), y + appearance.Pixels(4))
                });
                e.Graphics.SmoothingMode = smoothing;
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(appearance.Divider))
            {
                var y = e.Item.Height / 2;
                e.Graphics.DrawLine(pen, appearance.Pixels(8), y, e.Item.Width - appearance.Pixels(8), y);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(appearance.Border))
            using (var path = UiDrawing.RoundedRectangle(new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), appearance.Pixels(9)))
            {
                var smoothing = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawPath(pen, path);
                e.Graphics.SmoothingMode = smoothing;
            }
        }
    }

    internal sealed class ThemedMenuColors : ProfessionalColorTable
    {
        private readonly Color background;
        private readonly Color hover;
        private readonly Color border;

        public ThemedMenuColors(Color background, Color hover, Color border)
        {
            this.background = background;
            this.hover = hover;
            this.border = border;
        }

        public override Color ImageMarginGradientBegin { get { return background; } }
        public override Color ImageMarginGradientMiddle { get { return background; } }
        public override Color ImageMarginGradientEnd { get { return background; } }
        public override Color MenuItemSelected { get { return hover; } }
        public override Color MenuBorder { get { return border; } }
    }

    internal static class WindowChrome
    {
        private static bool? win11CornersSupported;

        public static bool SupportsWin11Corners
        {
            get
            {
                if (win11CornersSupported.HasValue) return win11CornersSupported.Value;
                return Environment.OSVersion.Version.Build >= 22000;
            }
        }

        public static void SetDarkTitleBar(IntPtr handle, bool dark)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }

            var enabled = dark ? 1 : 0;
            if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
            }
        }

        public static void ApplyFlyoutChrome(IntPtr handle, bool dark)
        {
            if (handle == IntPtr.Zero) return;
            SetDarkTitleBar(handle, dark);
            var round = 2; // DWMWCP_ROUND
            var hr = DwmSetWindowAttribute(handle, 33, ref round, sizeof(int));
            win11CornersSupported = (hr == 0);
            if (hr != 0) return;
            // Subtle crisp border matching CodexBar (COLORREF is 0x00BBGGRR)
            var borderColor = dark ? 0x00464242 : 0x00DFDBD8;
            DwmSetWindowAttribute(handle, 34, ref borderColor, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    }

    internal static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "AudioTray";

        public static bool IsEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                var value = key == null ? null : key.GetValue(AppName) as string;
                return !string.IsNullOrWhiteSpace(value);
            }
        }

        public static void SetEnabled(bool enabled)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null)
                {
                    return;
                }

                if (enabled)
                {
                    key.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
                }
                else
                {
                    key.DeleteValue(AppName, false);
                }
            }
        }
    }

    internal static class AppIcon
    {
        public static Icon Load()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidates = new[]
            {
                Path.Combine(baseDir, "AudioTray.ico"),
                Path.Combine(baseDir, "build", "AudioTray.ico"),
                Path.Combine(baseDir, "..", "build", "AudioTray.ico")
            };

            foreach (var candidate in candidates)
            {
                try
                {
                    var path = Path.GetFullPath(candidate);
                    if (File.Exists(path))
                    {
                        return new Icon(path);
                    }
                }
                catch
                {
                }
            }

            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                return null;
            }
        }
    }

    internal static class Dpi
    {
        private static float scale;

        public static float Scale
        {
            get
            {
                if (scale <= 0f)
                {
                    UpdateForPoint(Cursor.Position);
                }
                return scale;
            }
        }

        public static void UpdateForPoint(Point pt)
        {
            try
            {
                var monitor = MonitorFromPoint(new POINT { X = pt.X, Y = pt.Y }, 2);
                uint dpiX, dpiY;
                if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, 0, out dpiX, out dpiY) == 0 && dpiX > 0)
                {
                    scale = Math.Max(1f, dpiX / 96f);
                    return;
                }
            }
            catch
            {
            }
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    scale = Math.Max(1f, g.DpiX / 96f);
                }
            }
            catch
            {
                scale = 1f;
            }
        }

        public static int S(float dip)
        {
            return (int)Math.Round(dip * Scale);
        }

        public static float Sf(float dip)
        {
            return dip * Scale;
        }

        public static void Enable()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch
            {
            }
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Dpi.Enable();

            if (args.Any(arg => string.Equals(arg, "--self-test", StringComparison.OrdinalIgnoreCase)))
            {
                var devices = AudioManager.GetRenderDevices();
                var currentId = AudioManager.GetDefaultRenderDeviceId();
                var current = devices.FirstOrDefault(d => string.Equals(d.Id, currentId, StringComparison.Ordinal));
                Console.WriteLine("Current: {0} ({1}%)", current == null ? "Unknown audio device" : current.Name, Math.Round(AudioManager.GetDefaultRenderVolume() * 100));
                foreach (var device in devices)
                {
                    Console.WriteLine("Device: {0}", device.Name);
                }

                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayAppContext());
        }
    }
}

