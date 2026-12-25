using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Linq;

internal static unsafe class Bluetooth
{
    const string Lib = "BluetoothApis.dll";
    [StructLayout(LayoutKind.Explicit, CharSet=CharSet.Unicode, Size=560)]
    internal struct Info
    {
        [FieldOffset(0)] public int Size;
        [FieldOffset(8)] public ulong Address;
        [FieldOffset(16)] public uint Class;
        [FieldOffset(20)] public int Connected;
        [FieldOffset(64)] public fixed char Name[248];
        public string Label { get { fixed(char* p=Name) return new string(p); } }
        public string Id => Address.ToString("X12");
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Search { public int Size, Auth, Remembered, Unknown, Connected, Inquiry, Timeout; public IntPtr Radio; }
    [DllImport(Lib,SetLastError=true)] static extern IntPtr BluetoothFindFirstRadio(ref int size,out IntPtr radio);
    [DllImport(Lib)] static extern bool BluetoothFindNextRadio(IntPtr find,out IntPtr radio);
    [DllImport(Lib)] static extern bool BluetoothFindRadioClose(IntPtr find);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport(Lib,SetLastError=true)] static extern IntPtr BluetoothFindFirstDevice(ref Search search,ref Info info);
    [DllImport(Lib,SetLastError=true)] static extern bool BluetoothFindNextDevice(IntPtr find,ref Info info);
    [DllImport(Lib)] static extern bool BluetoothFindDeviceClose(IntPtr find);
    [DllImport(Lib)] static extern int BluetoothEnumerateInstalledServices(IntPtr radio,ref Info info,ref int count,[Out] Guid[] services);
    [DllImport(Lib)] static extern int BluetoothSetServiceState(IntPtr radio,ref Info info,ref Guid service,int enabled);
    public static Guid Service(string code) => new($"0000{code}-0000-1000-8000-00805f9b34fb");
    internal static readonly Dictionary<string,(string Title,string Detail,string Glyph,string Code)> Catalog=new(){
        ["111e"]=("Голосовая связь","Микрофон для звонков. Качество музыки может снизиться","Microphone","HFP"),
        ["1108"]=("Гарнитура","Голосовая связь для старых устройств","Microphone","HSP"),
        ["1131"]=("Микрофон гарнитуры","Режим гарнитуры Bluetooth","Microphone","HSP HS"),
        ["110b"]=("Стереозвук","Музыка, видео и игры в стерео","Headset","A2DP Sink"),
        ["110c"]=("Управление с компьютера","Отправка команд с ПК на наушники","Monitor","AVRCP Target"),
        ["110e"]=("Кнопки наушников","Пауза, воспроизведение и смена трека","Media","AVRCP"),
        ["110f"]=("Пульт воспроизведения","Управление проигрывателем с устройства","Media","AVRCP Controller"),
        ["110a"]=("Передача музыки на ПК","Стереопоток с устройства на компьютер","Sound","A2DP Source"),
        ["111f"]=("Шлюз громкой связи","Передача звонков с устройства на ПК","Microphone","HFP AG"),
        ["1112"]=("Шлюз гарнитуры","Аудиосвязь с внешним источником вызовов","Microphone","HSP AG")
    };
    public static readonly string[] Codes = Catalog.Keys.ToArray();
    static readonly Dictionary<Guid,string> ByGuid=Codes.ToDictionary(Service);
    static bool AudioRole(string code)=>code is "111e" or "1108" or "1131" or "110b";
    internal record Device(Info Data, HashSet<string> On, HashSet<string> Known,int? Charge=null)
    {
        internal HashSet<Guid> Other {get;init;}=new();
        internal bool Supports(string code,Profiles.Rule? rule)=>Catalog.ContainsKey(code) &&
            (Known.Contains(code) || On.Contains(code) || rule?.Choices.ContainsKey(code)==true);
        public string Suffix=>Data.Id[^4..];
        public override string ToString()=> Data.Label;
    }
    static HashSet<string> KnownProfiles(string id,HashSet<Guid> other)
    {
        var known=new HashSet<string>();
        using var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\BTHENUM");
        if(root!=null)
        foreach(var key in root.GetSubKeyNames())
        if(key.Length>=38 && Guid.TryParse(key.AsSpan(0,38),out var uuid)){
            using var branch=root.OpenSubKey(key);
            if(branch!=null && Array.Exists(branch.GetSubKeyNames(),s=>s.Contains("&"+id+"_",StringComparison.OrdinalIgnoreCase))){
                if(ByGuid.TryGetValue(uuid,out var code)) known.Add(code);
                else other.Add(uuid);
            }
        }
        return known;
    }
    static HashSet<string> Read(IntPtr radio,ref Info info,HashSet<Guid>? other=null)
    {
        var list=new Guid[128];
        int n=list.Length;
        int error=BluetoothEnumerateInstalledServices(radio,ref info,ref n,list);
        if(error!=0) throw new Win32Exception(error);
        var on=new HashSet<string>();
        for(int i=0;i<n;i++)
            if(ByGuid.TryGetValue(list[i],out var code))on.Add(code);
            else other?.Add(list[i]);
        return on;
    }
    public static List<Device> Scan(Action<IntPtr,Info,Device>? visit=null)
    {
        var devices=new List<Device>();
        Win32Exception? unavailable=null;
        int size=4;
        var radios=BluetoothFindFirstRadio(ref size,out var radio);
        if(radios==0) throw new Exception("Нет доступа к Bluetooth. Проверьте адаптер и включите Bluetooth.");
        try {
            do {
                try {
                    var search=new Search{Size=sizeof(Search),Auth=1,Remembered=1,Radio=radio};
                    var info=new Info{Size=sizeof(Info)};
                    var find=BluetoothFindFirstDevice(ref search,ref info);
                    if(find==0){
                        var e=Marshal.GetLastWin32Error();
                        if(e!=259) throw new Win32Exception(e);
                        continue;
                    }
                    try {
                        do {
                            var other=new HashSet<Guid>();
                            var known=KnownProfiles(info.Id,other);
                            if(!known.Any(AudioRole) && (info.Class & 0x1f00)!=0x400) continue;
                            HashSet<string> on;
                            try{on=Read(radio,ref info,other);}
                            catch(Win32Exception error){unavailable=error;continue;}
                            known.UnionWith(on);
                            var device=new Device(info,on,known,info.Connected!=0?Battery.Read(info.Id):null){Other=other};
                            devices.Add(device);
                            visit?.Invoke(radio,info,device);
                        } while(BluetoothFindNextDevice(find,ref info));
                    } finally { BluetoothFindDeviceClose(find); }
                } finally { CloseHandle(radio); }
            } while(BluetoothFindNextRadio(radios,out radio));
        } finally { BluetoothFindRadioClose(radios); }
        if(devices.Count==0 && unavailable!=null)throw unavailable;
        return devices;
    }
    public static void Set(IntPtr radio,Info info,string code,bool enabled)
    {
        if(Array.IndexOf(Codes,code)<0) throw new ArgumentException();
        var guid=Service(code);
        int error=BluetoothSetServiceState(radio,ref info,ref guid,enabled?1:0);
        for(int i=0;i<5;i++){
            if(Read(radio,ref info).Contains(code)==enabled) return;
            System.Threading.Thread.Sleep(300);
        }
        if(error!=0) throw new Win32Exception(error);
        throw new Exception("Windows не подтвердила изменение. Переподключите наушники.");
    }
}




