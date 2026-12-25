using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

internal static class Battery
{
    [StructLayout(LayoutKind.Sequential)]
    struct Key { public Guid Format; public uint Id; }
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint node,string instance,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,out byte data,ref uint length,uint flags);
    static int? ReadNode(string instance){
        if(CM_Locate_DevNodeW(out var node,instance,0)!=0)return null;
        var key=new Key{Format=new("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),Id=2};
        uint size=1;
        return CM_Get_DevNode_PropertyW(node,ref key,out var type,out var value,ref size,0)==0 &&
            type==3 && size==1 && value<=100?value:null;
    }
    public static int? Read(string address){
        try{
            foreach(string bus in new[]{"BTHENUM","BTHLE","BTHLEDEVICE"}){
                using var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+bus);
                if(root==null)continue;
                foreach(var kind in root.GetSubKeyNames()){
                    using var branch=root.OpenSubKey(kind);
                    if(branch==null)continue;
                    foreach(var sub in branch.GetSubKeyNames()){
                        string path=bus+"\\"+kind+"\\"+sub;
                        if(path.Contains(address,StringComparison.OrdinalIgnoreCase) && ReadNode(path) is int charge)return charge;
                    }
                }
            }
        }catch(Exception e) when(e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException){}
        return null;
    }
}
internal sealed class ChargeWarnings
{
    readonly Dictionary<string,int> sent=new();
    public bool ShouldNotify(string id,int? percent,bool enabled,int threshold){
        if(!enabled || percent>=threshold+5){sent.Remove(id);return false;}
        if(percent==null || percent>threshold)return false;
        int stage=percent<=5?2:1;
        if(sent.GetValueOrDefault(id)>=stage)return false;
        sent[id]=stage;
        return true;
    }
}
