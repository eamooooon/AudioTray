using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace AudioTray
{
    internal sealed class InputDeviceState
    {
        public string Id, Name;
        public int Volume;
        public bool Muted, IsDefault, CanAdjust;
    }

    internal sealed class OutputDeviceState
    {
        public string Id, Name;
        public int Volume;
        public bool Muted, CanAdjust;
    }

    internal sealed class ApplicationVolumeState
    {
        public string Id, Name;
        public string ExecutablePath;
        public int MinVolume, MaxVolume;
        public bool Muted, MixedMute;
    }

    // The SDK interfaces are flattened in vtable order. Interface casts below
    // share the same RCW, so only the original returned object is released.
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ITraySessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr guid, uint flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, uint flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out ITraySessionEnumerator enumerator);
        [PreserveSig] int RegisterSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterSessionNotification(IntPtr notification);
        [PreserveSig] int RegisterDuckNotification(IntPtr id, IntPtr notification);
        [PreserveSig] int UnregisterDuckNotification(IntPtr notification);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ITraySessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ITraySessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr context);
        [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr context);
        [PreserveSig] int GetGroupingParam(out Guid grouping);
        [PreserveSig] int SetGroupingParam(ref Guid grouping, IntPtr context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetProcessId(out uint processId);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ITraySimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, IntPtr context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    internal static class AudioControls
    {
        private const int ClsctxAll = 23;
        private const string ProcessPathPrefix = "path:";
        private static readonly Dictionary<string, string> ApplicationNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static void Release(object value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }

        private static int Percent(float value)
        {
            return Math.Max(0, Math.Min(100, (int)Math.Round(value * 100)));
        }

        public static List<InputDeviceState> GetInputs()
        {
            var result = new List<InputDeviceState>();
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection devices = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                string defaultId = AudioManager.GetDefaultDeviceId(EDataFlow.ECapture);
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(EDataFlow.ECapture, DeviceState.Active, out devices));
                uint count;
                Marshal.ThrowExceptionForHR(devices.GetCount(out count));
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice device = null;
                    object endpoint = null;
                    try
                    {
                        Marshal.ThrowExceptionForHR(devices.Item(i, out device));
                        string id;
                        Marshal.ThrowExceptionForHR(device.GetId(out id));
                        var state = new InputDeviceState { Id = id, Name = AudioManager.GetFriendlyName(device),
                            IsDefault = string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase) };
                        try
                        {
                            var iid = typeof(IAudioEndpointVolume).GUID;
                            Marshal.ThrowExceptionForHR(device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out endpoint));
                            var volume = (IAudioEndpointVolume)endpoint;
                            float level;
                            bool muted;
                            Marshal.ThrowExceptionForHR(volume.GetMasterVolumeLevelScalar(out level));
                            Marshal.ThrowExceptionForHR(volume.GetMute(out muted));
                            state.Volume = Percent(level);
                            state.Muted = muted;
                            state.CanAdjust = true;
                        }
                        catch (COMException) { }
                        catch (InvalidCastException) { }
                        result.Add(state);
                    }
                    catch (COMException) { } // Device may have been removed.
                    finally { Release(endpoint); Release(device); }
                }
            }
            finally { Release(devices); Release(enumerator); }
            return result;
        }

        public static void SetDefaultInput(string id)
        {
            RequireInput(id);
            AudioManager.SetDefaultRenderDevice(id);
        }

        private static void RequireInput(string id)
        {
            foreach (var input in GetInputs())
                if (string.Equals(input.Id, id, StringComparison.OrdinalIgnoreCase)) return;
            throw new InvalidOperationException("输入设备已不可用。");
        }

        public static void SetInputVolume(string id, int value)
        {
            ChangeInput(id, Math.Max(0, Math.Min(100, value)), null);
        }

        public static void SetInputMute(string id, bool muted)
        {
            ChangeInput(id, null, muted);
        }

        public static OutputDeviceState GetDefaultOutput()
        {
            var defaultId = AudioManager.GetDefaultDeviceId(EDataFlow.ERender);
            if (string.IsNullOrEmpty(defaultId)) return null;

            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            object endpoint = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                Marshal.ThrowExceptionForHR(enumerator.GetDevice(defaultId, out device));
                string id;
                Marshal.ThrowExceptionForHR(device.GetId(out id));
                if (!string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)) return null;

                var state = new OutputDeviceState { Id = id, Name = AudioManager.GetFriendlyName(device) };
                DeviceState deviceState;
                Marshal.ThrowExceptionForHR(device.GetState(out deviceState));
                if (deviceState != DeviceState.Active) return state;

                try
                {
                    var iid = typeof(IAudioEndpointVolume).GUID;
                    Marshal.ThrowExceptionForHR(device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out endpoint));
                    var volume = (IAudioEndpointVolume)endpoint;
                    float level;
                    bool muted;
                    Marshal.ThrowExceptionForHR(volume.GetMasterVolumeLevelScalar(out level));
                    Marshal.ThrowExceptionForHR(volume.GetMute(out muted));
                    state.Volume = Percent(level);
                    state.Muted = muted;
                    state.CanAdjust = true;
                }
                catch (COMException) { return state; }
                catch (InvalidCastException) { return state; }

                // A default-device switch during the read must not leave a stale row.
                if (!string.Equals(defaultId, AudioManager.GetDefaultDeviceId(EDataFlow.ERender), StringComparison.OrdinalIgnoreCase)) return null;
                return state;
            }
            finally { Release(endpoint); Release(device); Release(enumerator); }
        }

        public static void SetOutputVolume(string id, int value)
        {
            ChangeOutput(id, Math.Max(0, Math.Min(100, value)), null);
        }

        public static void SetOutputMute(string id, bool muted)
        {
            ChangeOutput(id, null, muted);
        }

        private static void RequireDefaultOutput(string id)
        {
            if (string.IsNullOrEmpty(id) || !string.Equals(id, AudioManager.GetDefaultDeviceId(EDataFlow.ERender), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("默认输出设备已改变，请重试。");
        }

        private static void ChangeOutput(string id, int? value, bool? muted)
        {
            RequireDefaultOutput(id);
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            object endpoint = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                Marshal.ThrowExceptionForHR(enumerator.GetDevice(id, out device));
                string deviceId;
                Marshal.ThrowExceptionForHR(device.GetId(out deviceId));
                if (!string.Equals(deviceId, id, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("默认输出设备已改变，请重试。");

                DeviceState deviceState;
                Marshal.ThrowExceptionForHR(device.GetState(out deviceState));
                if (deviceState != DeviceState.Active) throw new InvalidOperationException("默认输出设备已不可用。");

                var iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out endpoint));
                var volume = (IAudioEndpointVolume)endpoint;
                RequireDefaultOutput(id);
                var context = Guid.Empty;
                if (value.HasValue) Marshal.ThrowExceptionForHR(volume.SetMasterVolumeLevelScalar(value.Value / 100f, ref context));
                if (muted.HasValue) Marshal.ThrowExceptionForHR(volume.SetMute(muted.Value, ref context));
            }
            finally { Release(endpoint); Release(device); Release(enumerator); }
        }

        private static void ChangeInput(string id, int? value, bool? muted)
        {
            RequireInput(id);
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            object endpoint = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                Marshal.ThrowExceptionForHR(enumerator.GetDevice(id, out device));
                var iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out endpoint));
                var volume = (IAudioEndpointVolume)endpoint;
                var context = Guid.Empty;
                if (value.HasValue) Marshal.ThrowExceptionForHR(volume.SetMasterVolumeLevelScalar(value.Value / 100f, ref context));
                if (muted.HasValue) Marshal.ThrowExceptionForHR(volume.SetMute(muted.Value, ref context));
            }
            finally { Release(endpoint); Release(device); Release(enumerator); }
        }

        // Each visitor runs while the session RCW is alive. No COM objects are
        // retained across calls, including when devices disappear during a scan.
        private delegate void SessionVisitor(string id, string name, ITraySimpleAudioVolume volume);

        private static void ScanSessions(SessionVisitor visitor)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection devices = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(EDataFlow.ERender, DeviceState.Active, out devices));
                uint count;
                Marshal.ThrowExceptionForHR(devices.GetCount(out count));
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice device = null;
                    object managerObject = null;
                    ITraySessionEnumerator sessions = null;
                    try
                    {
                        Marshal.ThrowExceptionForHR(devices.Item(i, out device));
                        string deviceId;
                        Marshal.ThrowExceptionForHR(device.GetId(out deviceId));
                        var iid = typeof(ITraySessionManager2).GUID;
                        Marshal.ThrowExceptionForHR(device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out managerObject));
                        var manager = (ITraySessionManager2)managerObject;
                        Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out sessions));
                        int sessionCount;
                        Marshal.ThrowExceptionForHR(sessions.GetCount(out sessionCount));
                        for (int j = 0; j < sessionCount; j++)
                        {
                            object session = null;
                            try
                            {
                                Marshal.ThrowExceptionForHR(sessions.GetSession(j, out session));
                                var control = (ITraySessionControl2)session;
                                int state;
                                Marshal.ThrowExceptionForHR(control.GetState(out state));
                                if (state != 0 && state != 1) continue;
                                string id, name;
                                if (control.IsSystemSoundsSession() == 0)
                                {
                                    id = "system";
                                    name = "系统声音";
                                }
                                else
                                {
                                    uint pid;
                                    int hr = control.GetProcessId(out pid);
                                    Marshal.ThrowExceptionForHR(hr);
                                    if (hr != 0)
                                    {
                                        string instance;
                                        Marshal.ThrowExceptionForHR(control.GetSessionInstanceIdentifier(out instance));
                                        id = "session:" + deviceId + ":" + instance;
                                        name = "跨进程音频会话";
                                    }
                                    else
                                    {
                                        GetProcessIdentity(pid, out id, out name);
                                    }
                                }
                                visitor(id, name, (ITraySimpleAudioVolume)session);
                            }
                            catch (COMException) { } // Stale or inaccessible session.
                            catch (InvalidCastException) { }
                            finally { Release(session); }
                        }
                    }
                    catch (COMException) { } // Endpoint removed or unavailable.
                    catch (InvalidCastException) { }
                    finally { Release(sessions); Release(managerObject); Release(device); }
                }
            }
            finally { Release(devices); Release(enumerator); }
        }

        private static void GetProcessIdentity(uint pid, out string id, out string name)
        {
            id = "pid:" + pid;
            name = "进程 " + pid;
            try
            {
                using (var process = Process.GetProcessById((int)pid))
                {
                    try { name = process.ProcessName; } catch (InvalidOperationException) { }
                    try
                    {
                        var path = process.MainModule.FileName;
                        if (!string.IsNullOrEmpty(path))
                        {
                            id = ProcessPathPrefix + path;
                            name = Path.GetFileNameWithoutExtension(path);
                        }
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                    catch (NotSupportedException) { }
                    catch (System.Security.SecurityException) { }
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        public static List<ApplicationVolumeState> GetApplications()
        {
            var map = new Dictionary<string, ApplicationVolumeState>(StringComparer.OrdinalIgnoreCase);
            ScanSessions(delegate(string id, string name, ITraySimpleAudioVolume volume)
            {
                float level;
                bool muted;
                Marshal.ThrowExceptionForHR(volume.GetMasterVolume(out level));
                Marshal.ThrowExceptionForHR(volume.GetMute(out muted));
                ApplicationVolumeState state;
                int percent = Percent(level);
                if (!map.TryGetValue(id, out state))
                {
                    var path = id.StartsWith(ProcessPathPrefix, StringComparison.Ordinal) ? id.Substring(ProcessPathPrefix.Length) : null;
                    state = new ApplicationVolumeState
                    {
                        Id = id,
                        Name = GetApplicationName(path, name),
                        ExecutablePath = path,
                        MinVolume = percent,
                        MaxVolume = percent,
                        Muted = muted
                    };
                    map.Add(id, state);
                }
                else
                {
                    state.MinVolume = Math.Min(state.MinVolume, percent);
                    state.MaxVolume = Math.Max(state.MaxVolume, percent);
                    if (state.Muted != muted) state.MixedMute = true;
                    state.Muted = state.Muted && muted;
                }
            });
            return new List<ApplicationVolumeState>(map.Values);
        }

        private static string GetApplicationName(string path, string fallback)
        {
            if (string.Equals(fallback, "cloudmusic", StringComparison.OrdinalIgnoreCase)) return "网易云音乐";
            if (string.Equals(fallback, "msedge", StringComparison.OrdinalIgnoreCase)) return "Microsoft Edge";
            if (string.Equals(fallback, "weixin", StringComparison.OrdinalIgnoreCase)) return "微信";
            if (string.Equals(fallback, "wechatappex", StringComparison.OrdinalIgnoreCase)) return "微信组件";
            if (string.IsNullOrEmpty(path)) return fallback;

            string name;
            if (ApplicationNames.TryGetValue(path, out name)) return name;

            name = fallback;
            try
            {
                var version = FileVersionInfo.GetVersionInfo(path);
                var product = version.ProductName;
                var description = version.FileDescription;
                if (!string.IsNullOrWhiteSpace(product) && !string.Equals(product.Trim(), fallback, StringComparison.OrdinalIgnoreCase)) name = product.Trim();
                else if (!string.IsNullOrWhiteSpace(description)) name = description.Trim();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.ComponentModel.Win32Exception) { }
            catch (System.Security.SecurityException) { }

            if (ApplicationNames.Count >= 128) ApplicationNames.Clear();
            ApplicationNames[path] = name;
            return name;
        }

        public static void SetApplicationVolume(string id, int value)
        {
            ChangeApplication(id, Math.Max(0, Math.Min(100, value)), null);
        }

        public static void SetApplicationMute(string id, bool muted)
        {
            ChangeApplication(id, null, muted);
        }

        private static void ChangeApplication(string id, int? value, bool? muted)
        {
            int matched = 0;
            Exception failure = null;
            ScanSessions(delegate(string sessionId, string name, ITraySimpleAudioVolume volume)
            {
                if (!string.Equals(id, sessionId, StringComparison.OrdinalIgnoreCase)) return;
                matched++;
                try
                {
                    if (value.HasValue) Marshal.ThrowExceptionForHR(volume.SetMasterVolume(value.Value / 100f, IntPtr.Zero));
                    if (muted.HasValue) Marshal.ThrowExceptionForHR(volume.SetMute(muted.Value, IntPtr.Zero));
                }
                catch (COMException ex) { if (failure == null) failure = ex; }
            });
            if (failure != null) throw new InvalidOperationException("无法更新部分应用音频会话。", failure);
            if (matched == 0) throw new InvalidOperationException("应用音频会话已不可用。");
        }
    }
}
