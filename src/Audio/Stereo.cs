using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

internal static partial class Stereo
{
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator {
        void EnumAudioEndpoints();
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out Endpoint device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out Endpoint device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Endpoint {
        void Activate(ref Guid iid,int cls,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object result);
        void OpenPropertyStore();
        void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
        void GetState(out int state);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Volume {
        void Register(); void Unregister(); void Channels(); void SetDb();
        void SetMasterVolumeLevelScalar(float value,IntPtr context);
        void GetDb(); void GetMasterVolumeLevelScalar(out float value);
        void SetChannelDb(); void SetChannel(); void GetChannelDb(); void GetChannel();
        void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
    }
    internal record Level(int Percent,bool Muted,bool IsDefault=true);
    static bool IsMediaOutput(Enumerator enumerator,string id){
        // eRender, eMultimedia. A missing default must never redirect a write.
        if(enumerator.GetDefaultAudioEndpoint(0,1,out var media)<0)return false;
        try{
            media.GetId(out string actual);
            return string.Equals(id,actual,StringComparison.OrdinalIgnoreCase);
        }finally{Marshal.ReleaseComObject(media);}
    }
    internal static string? DefaultOutput(){
        var e=(Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
        try{
            if(e.GetDefaultAudioEndpoint(0,1,out var output)<0)return null;
            try{output.GetId(out string id);return id;}
            finally{Marshal.ReleaseComObject(output);}
        }finally{Marshal.ReleaseComObject(e);}
    }
    // Only the active A2DP endpoint with the exact Bluetooth address may be changed.
    static string? Find(string address){
        using var root=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render");
        if(root==null)return null;
        foreach(var name in root.GetSubKeyNames()){
            using var key=root.OpenSubKey(name);
            if(key?.GetValue("DeviceState") is not 1)continue;
            using var props=key.OpenSubKey("Properties");
            if(props?.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},2") is string path &&
                path.Contains(@"BTHENUM\{0000110B-",StringComparison.OrdinalIgnoreCase) &&
                path.Contains("&"+address+"_",StringComparison.OrdinalIgnoreCase))return "{0.0.0.00000000}."+name;
        }
        return null;
    }
    internal static T? Use<T,TAudio>(string address,Func<TAudio,bool,T> visit) where T:class where TAudio:class {
        var id=typeof(TAudio)==typeof(SessionMixer.Manager) && address.StartsWith("{0.0.0.",StringComparison.Ordinal)
            ?address:Find(address);
        if(id==null)return null;
        var enumerator=(Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
        Endpoint? endpoint=null;
        object? service=null;
        try{
            enumerator.GetDevice(id,out endpoint);
            endpoint.GetState(out int state);
            if(state!=1)return null;
            var iid=typeof(TAudio).GUID;
            endpoint.Activate(ref iid,23,IntPtr.Zero,out service);
            return visit((TAudio)service,typeof(TAudio)==typeof(Volume) && IsMediaOutput(enumerator,id));
        }finally{
            if(service!=null)Marshal.ReleaseComObject(service);
            if(endpoint!=null)Marshal.ReleaseComObject(endpoint);
            Marshal.ReleaseComObject(enumerator);
        }
    }
    public static Level? Access(string address,int? set=null,bool? muted=null){
        return Use<Level,Volume>(address,(volume,isDefault)=>{
            if(set!=null)volume.SetMasterVolumeLevelScalar(Math.Clamp(set.Value,0,100)/100f,IntPtr.Zero);
            if(muted!=null)volume.SetMute(muted.Value,IntPtr.Zero);
            volume.GetMasterVolumeLevelScalar(out float level);
            volume.GetMute(out bool silent);
            return new((int)Math.Round(level*100),silent,isDefault);
        });
    }
}

