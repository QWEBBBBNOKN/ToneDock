using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class SessionMixer
{
    internal record Item(string Id,string Name,int Percent,bool Muted,int Pid=0);

    [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface Manager {
        void GetAudioSessionControl(); void GetSimpleAudioVolume();
        void GetSessionEnumerator(out Sessions sessions);
    }
    [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface Sessions {
        void GetCount(out int count);
        void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);
    }
    [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Control {
        void GetState(out int state);
        void GetDisplayName(); void SetDisplayName(); void GetIconPath(); void SetIconPath();
        void GetGroupingParam(); void SetGroupingParam(); void Register(); void Unregister();
        void GetSessionIdentifier();
        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);
        void GetProcessId(out int pid);
        [PreserveSig] int IsSystemSoundsSession();
    }
    [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Volume {
        void SetMasterVolume(float level,IntPtr context);
        void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }

    static string Name(Control session){
        if(session.IsSystemSoundsSession()==0)return "Системные звуки";
        session.GetProcessId(out int pid);
        try{
            using var p=Process.GetProcessById(pid);
            return p.ProcessName;
        }catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){
            return $"Приложение {pid}";
        }
    }

    // Instance IDs distinguish sessions even when a browser has several streams.
    static List<Item> Visit(string address,string? target=null,int? percent=null,bool? muted=null){
        return Stereo.Use<List<Item>,Manager>(address,(manager,unused)=>{
            var items=new List<Item>();
            manager.GetSessionEnumerator(out var sessions);
            try{
                sessions.GetCount(out int count);
                for(int i=0;i<count;i++){
                    object? raw=null;
                    bool matched=false;
                    try{
                        sessions.GetSession(i,out raw);
                        var session=(Control)raw;
                        session.GetState(out int state);
                        if(state==2)continue;
                        session.GetSessionInstanceIdentifier(out string id);
                        if(target!=null && target!=id)continue;
                        matched=target!=null;
                        var volume=(Volume)raw;
                        if(matched){
                            if(percent.HasValue)volume.SetMasterVolume(Math.Clamp(percent.Value,0,100)/100f,IntPtr.Zero);
                            if(muted.HasValue)volume.SetMute(muted.Value,IntPtr.Zero);
                            items.Add(new Item(id,"",percent??0,muted??false));
                            break;
                        }
                        volume.GetMasterVolume(out float value);
                        volume.GetMute(out bool silent);
                        session.GetProcessId(out int pid);
                        items.Add(new Item(id,Name(session),(int)Math.Round(value*100),silent,pid));

                    }catch(COMException) when(!matched){
                        // Apps can stop playing between enumeration and lookup.
                    }finally{if(raw!=null)Marshal.ReleaseComObject(raw);}
                }
            }finally{Marshal.ReleaseComObject(sessions);}
            return items;
        })??new();
    }

    internal static List<Item> List(string address)=>Visit(address);
    internal static bool Set(string address,string id,int? percent=null,bool? muted=null)=>
        !string.IsNullOrEmpty(id) && Visit(address,id,percent,muted).Count>0;
}
