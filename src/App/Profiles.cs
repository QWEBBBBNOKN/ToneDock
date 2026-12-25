using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

internal sealed class Profiles
{
    readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ToneDock");
#if TD_CHECKS
    internal string FolderForTests=>Folder;
#endif
    string path=>Path.Combine(Folder,"profiles.json");
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Command => $"\"{Environment.ProcessPath}\" --tray";
    public static bool Startup {
        get { using var key=Registry.CurrentUser.OpenSubKey(Run); return key?.GetValue("ToneDock") as string==Command; }
        set {
            using var key=Registry.CurrentUser.CreateSubKey(Run);
            if(value) {
                key.SetValue("ToneDock",Command);
                if(key.GetValue("Ushi") is string old && old.EndsWith(@"\Ushi.exe"" --tray",StringComparison.OrdinalIgnoreCase)) key.DeleteValue("Ushi",false);
            }
            else key.DeleteValue("ToneDock",false);
        }
    }
    internal record Rule(string Name,Dictionary<string,bool> Choices,int Theme=-1,int? StartVolume=null,bool Follow=true,bool Notify=false,bool LowAlert=true,int Threshold=20,bool Artwork=true,int ArtworkType=0);
    public Dictionary<string,Rule> Rules { get; private set; }=new();
    Dictionary<string,HashSet<string>> disabled=new();
    public bool Auto {get; private set;}=true;
    public bool QuickVolume {get; private set;}=true;
    public bool Pulse {get; private set;}=true;
    internal record State(bool Auto, Dictionary<string,Rule> Rules, bool Pulse=true, Dictionary<string,HashSet<string>>? Disabled=null,bool QuickVolume=true);
    public Profiles(string? folder=null){
        if(folder!=null) Folder=folder;
        var source=folder==null && !File.Exists(path)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ushi","profiles.json"):path;
        if(!File.Exists(source)) return;
        var state=JsonSerializer.Deserialize<State>(File.ReadAllText(source));
        if(state?.Rules==null) throw new InvalidDataException(path);
        Auto=state.Auto;
        Pulse=state.Pulse;
        QuickVolume=state.QuickVolume;
        Rules=state.Rules;
        disabled=state.Disabled??new();
        foreach(var pair in Rules)Track(pair.Key,pair.Value,disabled);
    }
    // A disabled Windows service can disappear from BTHENUM. Keep its identity
    // separate from the rule so resetting preferences still allows restoring it.
    static void Track(string id,Rule rule,Dictionary<string,HashSet<string>> history){
        var codes=new HashSet<string>(history.GetValueOrDefault(id)??new());
        foreach(var pair in rule.Choices)
            if(!pair.Value && Bluetooth.Catalog.ContainsKey(pair.Key))codes.Add(pair.Key);
        if(codes.Count>0)history[id]=codes;
    }
    internal void IncludeHistory(Bluetooth.Device device){
        if(disabled.TryGetValue(device.Data.Id,out var codes))device.Known.UnionWith(codes);
    }
    public void Save(string? id=null,Rule? rule=null,bool? auto=null,bool? pulse=null,bool? quick=null){
        var next=new Dictionary<string,Rule>(Rules);
        if(id!=null){
            if(rule==null) next.Remove(id);
            else next[id]=rule;
        }
        var history=new Dictionary<string,HashSet<string>>(disabled);
        if(id!=null && rule!=null)Track(id,rule,history);
        Directory.CreateDirectory(Folder);
        File.WriteAllText(path+".tmp",JsonSerializer.Serialize(new State(auto??Auto,next,pulse??Pulse,history,quick??QuickVolume)));
        File.Move(path+".tmp",path,true);
        disabled=history;
        Rules=next;
        Auto=auto??Auto;
        Pulse=pulse??Pulse;
        QuickVolume=quick??QuickVolume;
    }
    public List<Bluetooth.Device> Refresh(string? manual=null){
        bool changed=false;
        var list=Bluetooth.Scan((radio,info,d)=>{
            if(manual!=null ? manual!=info.Id : !Auto || info.Connected==0) return;
            if(!Rules.TryGetValue(info.Id,out var rule) || (manual==null && !rule.Follow)) return;
            foreach(var code in Bluetooth.Codes){
                if(!rule.Choices.TryGetValue(code,out bool want)||want==d.On.Contains(code)) continue;
                Bluetooth.Set(radio,info,code,want);
                changed=true;
            }
        });
        if(changed)list=Bluetooth.Scan();
        foreach(var device in list)IncludeHistory(device);
        return list;
    }
}




