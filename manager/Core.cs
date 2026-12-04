using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AzLua {
    // 版本号与维护批次分开维护：批次跟着发布 tag（v0.2.19-r1-20261205-xxxxxx），
    // 展示时拼成 0.2.19-r1；升级主版本时只改 Version 并把 Batch 归回 r1。
    public static class BuildInfo {
        public const string Version = "0.2.19";
        public const string Batch = "r1";
        public const string Display = Version + "-" + Batch;
    }
    // 轻量诊断日志：管理器出问题时（尤其"进程自己没了"）留一条可查的线索。
    public static class Diag {
        static readonly object gate = new object();
        public static void Log(string message) {
            try {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "manager.log");
                try { if (new FileInfo(file).Length > 512 * 1024) File.Delete(file); } catch {}
                lock (gate) File.AppendAllText(file, DateTime.Now.ToString("MM-dd HH:mm:ss.fff") + "  " + message + Environment.NewLine);
            } catch {}
        }
    }
    public class Settings {
        public string Game = "";
        public string Launcher = "";
        public string RuntimeLibrary = "AzurLuaHost.dll";
        public Dictionary<string, bool> Enabled = new Dictionary<string, bool>();
        // 列表显示顺序（模组 ID）。未列出的模组按 ID 排在后面。
        public List<string> ModOrder = new List<string>();
        public TrialHotkey ManagerHotkey = new TrialHotkey{key=45};
        public bool ManagerHotkeyEnabled = true;
    }
    public class Mod {
        public string Id, Name, Version, Description, Entry, Directory;
        public string[] Depends;
        public bool Enabled;
    }
    public class ModStatus { public string id, state, message; }
    public class RuntimeStatus { public int schema, pid, main_thread; public string runtime; public ModStatus[] mods; }
    public class HeroEntry { public int id;public string name;public bool owned;public override string ToString(){return name+"  ("+id+")";} }
    public class HeroCatalog { public int schema;public HeroEntry[] heroes; }
    public class SkinEntry {public int id,hero_id;public string hero_name,name;public bool owned;public override string ToString(){return name+"  · "+(owned?"已拥有":"本地显示");}}
    public class SkinCatalog {public int schema;public SkinEntry[] skins;}
    public class VehicleEntry {public int id;public string name,kind;public bool local_available,owned;public override string ToString(){return (name??id.ToString())+"  · "+kind+(local_available?"":"  · 资源未下载");}}
    public class VehicleCatalog {public int schema;public VehicleEntry[] vehicles;}
    public class RosterSlot { public int slot,id;public string name;public override string ToString(){return "位置 "+(slot+1)+" · "+name;} }
    public class RosterCatalog { public int schema,current_slot;public RosterSlot[] slots; }
    public class BuildStep {public int value,level_cap;public string name;public override string ToString(){return name;}}
    public class HeroBuild {public int id;public BuildStep[] ranks,grades;}
    public class EquipmentChoice {public int config_id,owned_guid,level,quality=5;}
    public class EquipmentEntry:EquipmentChoice {public int type,rarity,max_level;public string name;public override string ToString(){return config_id==0?"不装备":(owned_guid>0?"背包 · ":"试用 · ")+name+(owned_guid>0?"  Lv."+level+"  #"+owned_guid:"  ("+config_id+")");}}
    public class BuildCatalog {public int schema;public HeroBuild[] heroes;public EquipmentEntry[] equipment;}
    public class TeamChoice {public int slot,hero_id,level=60,rank=1,grade;public string gear_mode="inherit";public EquipmentChoice[] equipment=Enumerable.Range(0,5).Select(i=>new EquipmentChoice()).ToArray();}
    public class TeamSlotState {public int slot,hero_id,level,rank,grade;public string state,message,gear_mode;}
    public class TeamRuntime {public int schema;public string phase,hotkey;public TeamSlotState[] slots;}
    public class FirstPersonOptions {public double fov=75,height_offset=.12,forward_offset=.16;public bool stable_head=true;}
    public class TrialHotkey {
        public int key=119;public bool control,alt,shift;
        public void Validate(){if(key<8||key>254||new[]{16,17,18,27,91,92,160,161,162,163,164,165}.Contains(key)||(alt&&key==115)||(control&&alt&&key==46))throw new Exception("请选择普通按键或 Ctrl / Alt / Shift 组合，避免系统保留快捷键。");}
        public override string ToString(){return (control?"Ctrl + ":"")+(alt?"Alt + ":"")+(shift?"Shift + ":"")+((System.Windows.Forms.Keys)key).ToString();}
    }
    public class Store {
        // Quote for the Windows argv parser, including backslashes before quotes/end.
        public static string QuoteArgument(string value) {
            if(value==null)throw new ArgumentNullException("value");
            var result=new StringBuilder("\"");int slashes=0;
            foreach(char c in value){
                if(c=='\\'){slashes++;continue;}
                result.Append('\\',c=='"'?slashes*2+1:slashes);result.Append(c);slashes=0;
            }
            result.Append('\\',slashes*2);return result.Append('"').ToString();
        }
        public readonly string Root;
        public Settings Config;
        public string ModsPath { get { return Path.Combine(Root,"mods"); } }
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        internal static FileStream SharedReader(string file) { return new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete); }
        static string ReadShared(string file) { using(var stream=SharedReader(file))using(var reader=new StreamReader(stream,Encoding.UTF8,true))return reader.ReadToEnd(); }
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool WritePrivateProfileString(string section,string key,string value,string file);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
        static extern uint GetPrivateProfileString(string section,string key,string fallback,StringBuilder value,uint size,string file);
        static string LoaderSetting(string file,string key){var value=new StringBuilder(32768);GetPrivateProfileString("Loader",key,"",value,32768,file);return value.ToString();}
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ProcessEntry {
            public uint size,usage,pid; public UIntPtr heap; public uint module,threads,parent; public int priority; public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string executable;
        }
        [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32FirstW(IntPtr snapshot,ref ProcessEntry entry);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32NextW(IntPtr snapshot,ref ProcessEntry entry);
        [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
        bool GameProcessExists(int pid) {
            IntPtr snapshot=CreateToolhelp32Snapshot(2,0);if(snapshot==new IntPtr(-1))return false;
            try { var entry=new ProcessEntry{size=(uint)Marshal.SizeOf(typeof(ProcessEntry))};
                for(bool ok=Process32FirstW(snapshot,ref entry);ok;ok=Process32NextW(snapshot,ref entry))
                    if(entry.pid==pid&&String.Equals(entry.executable,Path.GetFileName(Config.Game),StringComparison.OrdinalIgnoreCase))return true;
                return false;
            }finally{CloseHandle(snapshot);}
        }
        public Store(string root) {
            Root=Path.GetFullPath(root);Directory.CreateDirectory(ModsPath);
            ReloadSettings();
        }
        Settings ReadSettings() {
            string file=Path.Combine(Root,"settings.json");
            var settings=File.Exists(file)?Json.Deserialize<Settings>(ReadShared(file)):new Settings();
            if(settings==null||settings.Enabled==null)throw new Exception("管理器设置无效。");
            return settings;
        }
        internal void ReloadSettings() { Config=ReadSettings(); }
        internal void UpdateSettings(Action<Settings> update) {
            using(LockModChanges()){
                ReloadSettings();
                update(Config);
                try{SaveConfigurationOnly();}
                catch{ReloadSettings();throw;}
            }
        }
        public static void Write(string file,string value,Encoding encoding) { Write(file,value,encoding,null,false); }
        static void Write(string file,string value,Encoding encoding,string backup,bool createOnly) {
            string temp=file+".tmp-"+Guid.NewGuid().ToString("N");
            try {
                File.WriteAllText(temp,value,encoding);
                for(int attempt=0;;attempt++){
                    try{
                        if(!createOnly&&(backup!=null||File.Exists(file)))File.Replace(temp,file,backup);
                        else File.Move(temp,file);
                        break;
                    }catch(IOException error){
                        int code=error.HResult&0xffff;
                        if(attempt>=3||(code!=32&&code!=33))throw;
                        System.Threading.Thread.Sleep(10*(attempt+1));
                    }
                }
            }
            finally { if(File.Exists(temp))File.Delete(temp); }
        }
        public void Save() {
            using(LockModChanges())SaveUnlocked();
        }
        internal IDisposable LockModChanges() {
            try{return new FileStream(Local(Root,".mod-update.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){throw new Exception("模组正在更新或保存，请稍候重试。");}
        }
        internal void SaveConfigurationOnly(){Write(Path.Combine(Root,"settings.json"),Json.Serialize(Config),new UTF8Encoding(false));}
        void SaveUnlocked() {
            var ini=new StringBuilder("[mods]\r\n");
            foreach(var entry in Config.Enabled.OrderBy(x=>x.Key))ini.Append(entry.Key+"="+(entry.Value?"1":"0")+"\r\n");
            string path=Path.Combine(Root,"enabled.ini");
            string settings=Path.Combine(Root,"settings.json");
            string backup=File.Exists(settings)?settings+".previous-"+Guid.NewGuid().ToString("N"):null;
            Write(settings,Json.Serialize(Config),new UTF8Encoding(false),backup,backup==null);
            try{Write(path,ini.ToString(),Encoding.Unicode);}
            catch{
                if(backup==null)File.Delete(settings);
                else File.Replace(backup,settings,null);
                throw;
            }
            if(backup!=null)File.Delete(backup);
            WritePrivateProfileString(null,null,null,path);
        }
        internal string Requested(string id) {
            if(!Id(id))throw new Exception("无效模组 ID。");
            const string missing="__AZURLUA_MISSING__";var text=new StringBuilder(64);
            GetPrivateProfileString("mods",id,missing,text,(uint)text.Capacity,Path.Combine(Root,"enabled.ini"));
            return text.ToString()==missing?null:text.ToString();
        }
        internal void Request(string id,string value) {
            if(!Id(id)||(value!=null&&value!="0"&&value!="1"))throw new Exception("无效模组启用请求。");
            if(!WritePrivateProfileString("mods",id,value,Path.Combine(Root,"enabled.ini")))throw new IOException("无法写入模组启用状态。");
        }
        internal bool GameRunning() {
            string name=Path.GetFileNameWithoutExtension(Config.Game??"");if(String.IsNullOrWhiteSpace(name))return false;
            var processes=Process.GetProcessesByName(name);try{return processes.Length>0;}finally{foreach(var process in processes)process.Dispose();}
        }
        static bool Id(string id) { return !String.IsNullOrEmpty(id)&&Regex.IsMatch(id,@"^[a-z0-9][a-z0-9._-]{0,95}$")&&id!="."&&id!=".."; }
        static void NoLinks(string path) { if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new Exception("不支持链接路径："+path); }
        public static string Local(string root,string relative) {
            if(String.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Contains(":"))throw new Exception("无效包内路径。");
            string prefix=Path.GetFullPath(root).TrimEnd('\\','/')+Path.DirectorySeparatorChar;
            string path=Path.GetFullPath(Path.Combine(prefix,relative));
            if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new Exception("包内路径越界。");
            string current=path;
            while(current!=null&&current.Length>=prefix.Length){if(File.Exists(current)||Directory.Exists(current))NoLinks(current);current=Path.GetDirectoryName(current);}
            return path;
        }
        public static Mod ReadMod(string root) { return ReadMod(root,null); }
        static Mod ReadMod(string root,string expectedId) {
            NoLinks(root);string file=Path.Combine(root,"mod.ini");NoLinks(file);
            if(new FileInfo(file).Length>16384)throw new InvalidDataException("mod.ini 超过 16 KiB。");
            var values=new Dictionary<string,string>();string section="";
            var allowed=new HashSet<string>(new[]{"api","id","name","version","entry","description","depends","enabled"});
            foreach(string raw in File.ReadAllLines(file,Encoding.UTF8)){
                string line=raw.Trim();if(line.Length==0||line.StartsWith(";")||line.StartsWith("#"))continue;
                if(line.StartsWith("[")){section=line;if(section!="[mod]")throw new InvalidDataException("未知模组分区。");continue;}
                int at=line.IndexOf('=');if(section!="[mod]"||at<1)throw new InvalidDataException("清单格式错误。");
                string key=line.Substring(0,at).Trim();if(!allowed.Contains(key)||values.ContainsKey(key))throw new InvalidDataException("未知或重复字段："+key);
                values.Add(key,line.Substring(at+1).Trim());
            }
            Func<string,string> get=k=>values.ContainsKey(k)?values[k]:"";
            if(get("api")!="azlua1"||!Id(get("id")))throw new InvalidDataException("需要 api=azlua1 和合法模组 ID。");
            if(expectedId!=null&&get("id")!=expectedId)throw new IOException("目标目录中的模组 ID 不匹配，已保留原目录："+root);
            string entry=get("entry");
            if(!entry.EndsWith(".lua",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("缺少 Lua 入口文件。");
            string script=Local(root,entry);
            FileAttributes scriptAttributes;
            try{scriptAttributes=File.GetAttributes(script);}
            catch(FileNotFoundException){throw new InvalidDataException("缺少 Lua 入口文件。");}
            catch(DirectoryNotFoundException){throw new InvalidDataException("缺少 Lua 入口文件。");}
            if((scriptAttributes&FileAttributes.Directory)!=0)throw new InvalidDataException("缺少 Lua 入口文件。");
            if(get("enabled")!="true"&&get("enabled")!="false")throw new InvalidDataException("enabled 必须是 true 或 false。");
            string[] deps=get("depends").Length==0?new string[0]:get("depends").Split(',').Select(x=>x.Trim()).ToArray();
            if(deps.Length>32||deps.Any(x=>!Id(x)||x==get("id"))||deps.Distinct().Count()!=deps.Length)throw new InvalidDataException("模组依赖无效。");
            return new Mod{Id=get("id"),Name=get("name").Length==0?get("id"):get("name"),Version=get("version"),Description=get("description"),Entry=entry,Directory=Path.GetFullPath(root),Depends=deps,Enabled=get("enabled")=="true"};
        }
        public List<Mod> Scan(List<string> errors) {
            return Scan(errors,ReadSettings());
        }
        List<Mod> Scan(List<string> errors,Settings settings) {
            var result=new List<Mod>();var seen=new HashSet<string>();
            foreach(string dir in Directory.GetDirectories(ModsPath).OrderBy(x=>x)){
                try{
                    if(!File.Exists(Path.Combine(dir,"mod.ini")))continue;
                    Mod mod=ReadMod(dir);if(!seen.Add(mod.Id))throw new Exception("重复模组 ID："+mod.Id);
                    bool value;if(settings.Enabled.TryGetValue(mod.Id,out value))mod.Enabled=value;
                    result.Add(mod);
                }catch(Exception e){errors.Add(Path.GetFileName(dir)+"："+e.Message);}
            }
            ApplyModOrder(result,settings.ModOrder);
            return result;
        }
        // 用户拖动过的顺序优先；没记录过的按 ID 排在后面，保证新装模组不会插到中间。
        static void ApplyModOrder(List<Mod> mods,List<string> order) {
            if(order==null||order.Count==0)return;
            var rank=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<order.Count;i++){
                string id=order[i];if(String.IsNullOrEmpty(id)||rank.ContainsKey(id))continue;
                rank[id]=i;
            }
            if(rank.Count==0)return;
            mods.Sort((a,b)=>{
                int left,right;bool hasLeft=rank.TryGetValue(a.Id,out left),hasRight=rank.TryGetValue(b.Id,out right);
                if(hasLeft&&hasRight)return left.CompareTo(right);
                if(hasLeft!=hasRight)return hasLeft?-1:1;
                return StringComparer.OrdinalIgnoreCase.Compare(a.Id,b.Id);
            });
        }
        public void SaveModOrder(IEnumerable<string> ids) {
            var order=ids.Where(Id).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            UpdateSettings(settings=>settings.ModOrder=order);
        }
        public static List<Mod> Order(IEnumerable<Mod> source) {
            var active=source.Where(x=>x.Enabled).ToDictionary(x=>x.Id);var result=new List<Mod>();var marks=new Dictionary<string,int>();
            Action<string> visit=null;
            visit=id=>{
                if(!active.ContainsKey(id))throw new Exception("缺少或未启用依赖："+id);
                int mark;if(marks.TryGetValue(id,out mark)){if(mark==1)throw new Exception("循环依赖："+id);if(mark==2)return;}
                marks[id]=1;foreach(string dep in active[id].Depends)visit(dep);marks[id]=2;result.Add(active[id]);
            };
            foreach(string id in active.Keys.OrderBy(x=>x))visit(id);return result;
        }
        public void SetEnabled(Mod mod,bool enabled,IEnumerable<Mod> all) {
            using(LockModChanges()){
                ReloadSettings();
                var current=Scan(new List<string>(),Config);
                var target=current.SingleOrDefault(x=>x.Id==mod.Id);
                if(target==null)throw new Exception("模组已变更，请刷新列表。");
                target.Enabled=enabled;Order(current);
                Config.Enabled[mod.Id]=enabled;
                try{SaveUnlocked();}catch{ReloadSettings();throw;}
                var states=current.ToDictionary(x=>x.Id,x=>x.Enabled);
                foreach(var item in all){bool state;if(states.TryGetValue(item.Id,out state))item.Enabled=state;}
                mod.Enabled=enabled;
            }
        }
        internal static void ExtractModArchive(string zipFile,string stage) {
            const long limit=128L*1024*1024;
            var buffer=new byte[64*1024];
            using(var zip=ZipFile.OpenRead(zipFile)){
                long total=0;
                if(zip.Entries.Count>10000)throw new Exception("压缩包文件数超限。");
                foreach(var entry in zip.Entries){
                    if(entry.Length>limit-total)throw new Exception("Lua 模组包超过 128 MiB。");
                    if(((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new Exception("包内包含链接。");
                    string relative=entry.FullName.Replace('/','\\');string path=Local(stage,relative);
                    if(relative.EndsWith("\\")){Directory.CreateDirectory(path);continue;}
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    long written=0;
                    using(Stream input=entry.Open())using(Stream output=new FileStream(path,FileMode.CreateNew)){
                        int read;
                        while((read=input.Read(buffer,0,buffer.Length))>0){
                            total+=read;written+=read;
                            if(total>limit)throw new Exception("Lua 模组包超过 128 MiB。");
                            if(written>entry.Length)throw new InvalidDataException("模组包文件实际大小与目录记录不符。");
                            output.Write(buffer,0,read);
                        }
                    }
                    if(written!=entry.Length)throw new InvalidDataException("模组包文件实际大小与目录记录不符。");
                }
            }
        }
        public Mod Import(string zipFile) { string backup;return Import(zipFile,out backup); }
        internal Mod Import(string zipFile,out string backup) {
            backup=null;
            string stage=Path.Combine(Root,".import-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
            try {
                ExtractModArchive(zipFile,stage);
                string[] found=Directory.GetFiles(stage,"mod.ini",SearchOption.AllDirectories);
                if(found.Length!=1)throw new Exception("压缩包需要且只能包含一个 mod.ini。");
                Mod mod=ReadMod(Path.GetDirectoryName(found[0]));
                using(LockModChanges()){
                    ReloadSettings();
                    string destination=Local(ModsPath,mod.Id);
                    if(Scan(new List<string>(),Config).Any(x=>x.Id==mod.Id))throw new Exception("已存在相同 ID 的完整模组。请在模组列表中查找 "+mod.Id+"。");
                    if(Directory.Exists(destination)){
                        backup=RepairModImport(mod,destination);
                        bool preference;
                        if(Config.Enabled.TryGetValue(mod.Id,out preference))mod.Enabled=preference;
                    }else{
                        if(File.Exists(destination))throw new IOException("同名文件占用了模组目录："+destination);
                        Config.Enabled[mod.Id]=false;SaveUnlocked();
                        Directory.Move(mod.Directory,destination);
                        mod.Enabled=false;
                    }
                    mod.Directory=destination;
                    return mod;
                }
            }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
        }
        string RepairModImport(Mod mod,string destination) {
            NoLinks(destination);
            try{
                ReadMod(destination,mod.Id);
                throw new Exception("目标目录已有完整模组，已保留原目录："+destination);
            }catch(InvalidDataException){}catch(FileNotFoundException){}
            if(GameRunning())throw new Exception("发现残缺模组 "+mod.Id+"。请退出游戏后重新导入 ZIP，管理器会备份并修复它。");
            string backup=Local(Root,Path.Combine("backups","mod-repairs",mod.Id+"-"+Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            Directory.Move(destination,backup);
            try{Directory.Move(mod.Directory,destination);}
            catch(Exception error){
                try{Directory.Move(backup,destination);}
                catch(Exception rollback){throw new IOException("修复失败，旧文件仍在备份目录："+backup,new AggregateException(error,rollback));}
                throw;
            }
            return backup;
        }
        public void DeleteMod(Mod mod, IEnumerable<Mod> all) {
            if(mod==null)throw new Exception("请先选择一个模组。");
            using(LockModChanges()){
                ReloadSettings();
                if(GameRunning())throw new Exception("请先退出游戏，再删除模组。");
                var current=Scan(new List<string>(),Config);
                string target=Path.GetFullPath(mod.Directory);
                if(!current.Any(x=>x.Id==mod.Id&&String.Equals(x.Directory,target,StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("模组目录已变更，请刷新列表。");
                var blockers=current.Where(x=>x.Id!=mod.Id&&x.Enabled&&x.Depends.Contains(mod.Id)).Select(x=>x.Name).ToArray();
                if(blockers.Length>0)throw new Exception("以下已启用模组依赖它，请先停用："+String.Join("、",blockers));
                string cfgFile=Local(Root,Path.Combine("config",mod.Id+".ini"));
                string stage=Local(Root,".delete-"+Guid.NewGuid().ToString("N"));
                Directory.Move(target,stage);
                try{
                    Config.Enabled.Remove(mod.Id);SaveUnlocked();
                }catch{
                    Directory.Move(stage,target);
                    ReloadSettings();throw;
                }
                Directory.Delete(stage,true);
                if(File.Exists(cfgFile))File.Delete(cfgFile);
            }
        }
        public RuntimeStatus LiveStatus() {
            string file=Path.Combine(Root,"status.json");if(!File.Exists(file)||DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromSeconds(10))return null;
            try{var value=Json.Deserialize<RuntimeStatus>(ReadShared(file));if(value==null||value.schema!=1)return null;
                if(!GameProcessExists(value.pid))return null;return value;
            }catch{return null;}
        }
        internal static bool IsKnownProxy(string path) {
            if(!File.Exists(path))return false;
            NoLinks(path);
            using(var file=File.OpenRead(path))using(var sha=SHA256.Create()){
                string hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
                using(var resource=typeof(Store).Assembly.GetManifestResourceStream("azurlua.proxy.sha256")){
                    if(resource!=null)using(var reader=new StreamReader(resource)){
                        if(String.Equals(reader.ReadToEnd().Trim(),hash,StringComparison.OrdinalIgnoreCase))return true;
                    }
                }
                using(var legacy=typeof(Store).Assembly.GetManifestResourceStream("azurlua.legacy-proxies.sha256")){
                    if(legacy==null)return false;
                    using(var reader=new StreamReader(legacy)){
                        string line;
                        while((line=reader.ReadLine())!=null)
                            if(String.Equals(line.Trim(),hash,StringComparison.OrdinalIgnoreCase))return true;
                    }
                }
                return false;
            }
        }
        // 配置里的运行时库名可能是旧版本号（默认值 AzurLuaHost.dll），而管理器目录里实际是
        // AzurLuaHost.0.2.2.dll 这种带版本号的文件。找不到时自动在根目录挑一个版本最高的顶上，并写回配置。
        internal string RuntimePath(bool persistFallback=true) {
            try {
                string configured=Local(Root,Config.RuntimeLibrary??"");
                if(File.Exists(configured))return configured;
            }catch{}
            string best=null;
            try {
                foreach(string file in Directory.GetFiles(Root,"AzurLuaHost*.dll")){
                    string name=Path.GetFileName(file);
                    if(!Regex.IsMatch(name,@"^AzurLuaHost(?:\.[0-9]+)*\.dll$",RegexOptions.IgnoreCase))continue;
                    if(best==null||NewerHost(name,best))best=name;
                }
            }catch{}
            if(best==null)return null;
            Config.RuntimeLibrary=best;
            if(persistFallback)try{
                using(LockModChanges()){
                    var settings=ReadSettings();
                    settings.RuntimeLibrary=best;
                    Write(Path.Combine(Root,"settings.json"),Json.Serialize(settings),new UTF8Encoding(false));
                }
            }catch(Exception error){Diag.Log("Could not save detected runtime: "+error.Message);}
            try{return Local(Root,best);}catch{return null;}
        }
        static bool NewerHost(string a,string b) {
            Func<string,int[]> parts=name=>Regex.Matches(Path.GetFileNameWithoutExtension(name),@"\d+").Cast<Match>().Select(m=>Int32.Parse(m.Value)).ToArray();
            int[] left=parts(a),right=parts(b);
            for(int i=0;i<Math.Max(left.Length,right.Length);i++){
                int x=i<left.Length?left[i]:0,y=i<right.Length?right[i]:0;
                if(x!=y)return x>y;
            }
            return false;
        }
        internal static bool IsAzurLuaBootstrap(string path) {NoLinks(path);
            return Regex.IsMatch(Path.GetFileName(LoaderSetting(path,"Library")),@"^AzurLuaHost(?:\.[0-9]+)*\.dll$",RegexOptions.IgnoreCase);
        }
        internal void WriteBootstrap(string ini,bool repair) {
            string game=String.IsNullOrWhiteSpace(Config.Game)?null:Path.GetFullPath(Config.Game),runtime=RuntimePath();
            if(game==null||!File.Exists(game))
                throw new Exception("请先在「设置」里选择游戏启动 EXE（AzurPromilia_Game\\AzurPromilia.exe）。");
            if(runtime==null)
                throw new Exception("管理器目录缺少 Lua 运行时 DLL（AzurLuaHost*.dll），请重新解压完整包。");
            if(!File.Exists(Path.Combine(Root,"runtime","bootstrap.lua")))
                throw new Exception("管理器目录缺少 runtime\\bootstrap.lua，请重新解压完整包。");
            if(GameRunning())throw new Exception("请先退出游戏，再修改 AzurLua 引导配置。");
            string backup=null;
            int delay=0;
            if(repair&&File.Exists(ini)){
                if(!IsAzurLuaBootstrap(ini))throw new Exception("无法确认现有引导配置属于 AzurLua，已保留原文件。");
                string enabled=LoaderSetting(ini,"Enabled");
                if(enabled=="0")throw new Exception("AzurLua 引导已关闭，请在退出游戏后通过主界面重新开启注入模式。");
                if(!Int32.TryParse(LoaderSetting(ini,"DelayMs"),out delay)||delay<0||delay>30000)delay=0;
                backup=ini+".azurlua-"+Guid.NewGuid().ToString("N")+".bak";
            }
            string logs=Path.Combine(Root,"logs");
            Write(ini,"[Loader]\r\nEnabled=1\r\nGame="+game+"\r\nLibrary="+runtime+"\r\nLogDirectory="+logs+"\r\nDelayMs="+delay+"\r\n",Encoding.Unicode,backup,backup==null);
            WritePrivateProfileString(null,null,null,ini);
        }
        public string Check() { return Check(false); }
        internal string RepairInjection() {
            using(LockModChanges()){
                string game=(Config.Game??"").Trim();
                if(!File.Exists(game)||!String.Equals(Path.GetExtension(game),".exe",StringComparison.OrdinalIgnoreCase))
                    throw new Exception("请先在「设置」里选择游戏启动 EXE。");
                if(GameRunning())throw new Exception("请先退出游戏，再修复 AzurLua 注入。");
                if(!String.IsNullOrEmpty(Environment.GetEnvironmentVariable("APMI_XINPUT_CONFIG")))
                    throw new Exception("当前使用 APMI_XINPUT_CONFIG 指定的引导配置，请先检查该配置。");

                game=Path.GetFullPath(game);
                string dir=Path.GetDirectoryName(game);
                string proxy=Path.Combine(dir,"xinput1_4.dll"),ini=Path.Combine(dir,"azurlua-bootstrap.ini");
                bool hasProxy=File.Exists(proxy),hasIni=File.Exists(ini);
                if(!hasProxy&&!hasIni)throw new Exception("当前处于纯净模式。如需启用 AzurLua，请点击「切为注入模式」。");
                if(hasIni&&!IsAzurLuaBootstrap(ini))
                    throw new Exception("无法确认现有引导配置属于 AzurLua，已保留原文件。");
                if(hasIni&&LoaderSetting(ini,"Enabled")=="0")
                    throw new Exception("AzurLua 引导已关闭，请先确认是否需要重新开启注入模式。");

                bool needsProxy=!hasProxy||!IsKnownProxy(proxy);
                if(needsProxy&&!hasIni)
                    throw new Exception("缺少可确认的 AzurLua 引导配置，已保留现有 DLL。");
                string runtime=RuntimePath(false);
                if(runtime==null||!File.Exists(Path.Combine(Root,"runtime","bootstrap.lua")))
                    throw new Exception("管理器目录缺少 Lua 运行时或引导脚本，请重新解压完整包。");
                bool needsBootstrap=!BootstrapMatches(ini,game,runtime);
                if(!needsProxy&&!needsBootstrap)return "AzurLua 注入与引导配置正常。";

                string staged=null,backup=null;
                bool replaced=false;
                try{
                    if(needsProxy){
                        string stash=Local(Root,Path.Combine("proxy_stash","xinput1_4.dll"));
                        if(!IsKnownProxy(stash))
                            throw new Exception("缺少通过校验的备用 AzurLua 代理，请先解压完整绿色包。");
                        staged=proxy+".azurlua-"+Guid.NewGuid().ToString("N")+".tmp";
                        File.Copy(stash,staged,false);
                        if(!IsKnownProxy(staged))throw new Exception("备用代理校验失败，已保留原文件。");
                        if(GameRunning())throw new Exception("请先退出游戏，再修复 AzurLua 注入。");
                        if(hasProxy){
                            backup=proxy+".azurlua-"+Guid.NewGuid().ToString("N")+".bak";
                            File.Replace(staged,proxy,backup);
                        }else File.Move(staged,proxy);
                        replaced=true;
                    }
                    if(needsBootstrap)WriteBootstrap(ini,true);
                }catch{
                    if(replaced){
                        if(backup==null)File.Delete(proxy);
                        else File.Replace(backup,proxy,null);
                    }
                    throw;
                }finally{
                    if(staged!=null&&File.Exists(staged))File.Delete(staged);
                }
                if(backup!=null)return "已修复 AzurLua 注入，原 DLL 已备份："+Environment.NewLine+backup;
                if(needsProxy)return needsBootstrap?"已恢复 AzurLua 代理和引导配置。":"已从备用文件恢复 AzurLua 代理。";
                return "已将 AzurLua 引导绑定到当前管理器。";
            }
        }

        static bool BootstrapMatches(string ini,string game,string runtime) {
            return File.Exists(ini)&&LoaderSetting(ini,"Enabled")=="1"
                &&String.Equals(LoaderSetting(ini,"Game"),game,StringComparison.OrdinalIgnoreCase)
                &&String.Equals(LoaderSetting(ini,"Library"),runtime,StringComparison.OrdinalIgnoreCase);
        }

        internal string Check(bool repairBootstrap) {
            var errors=new List<string>();var mods=Scan(errors);if(errors.Count>0)throw new Exception(String.Join(Environment.NewLine,errors));Order(mods);
            if(!File.Exists(Config.Game)||!String.Equals(Path.GetExtension(Config.Game),".exe",StringComparison.OrdinalIgnoreCase))throw new Exception("请选择游戏启动 EXE。");
            string runtime=RuntimePath();
            if(runtime==null||!File.Exists(runtime)||!File.Exists(Path.Combine(Root,"runtime","bootstrap.lua")))throw new Exception("Lua 运行时不完整。");
            string proxy=Path.Combine(Path.GetDirectoryName(Config.Game),"xinput1_4.dll");if(!File.Exists(proxy))throw new Exception("XInput 启动入口不存在。");
            string ini=Path.Combine(Path.GetDirectoryName(Config.Game),"azurlua-bootstrap.ini");
            string explicitIni=Environment.GetEnvironmentVariable("APMI_XINPUT_CONFIG");
            string activeIni=String.IsNullOrEmpty(explicitIni)?ini:explicitIni;
            string result="自检通过："+mods.Count(x=>x.Enabled)+" 个 Lua 模组已启用。";
            if(BootstrapMatches(activeIni,Path.GetFullPath(Config.Game),runtime))return result;
            if(!String.IsNullOrEmpty(explicitIni))throw new Exception("APMI_XINPUT_CONFIG 指定的引导配置与当前安装不匹配："+explicitIni);
            if(!repairBootstrap)throw new Exception("XInput 尚未指向此游戏及 Lua 运行时，请运行安装脚本。");
            if(!IsKnownProxy(proxy))throw new Exception("无法确认现有 xinput1_4.dll 属于 AzurLua。已保留文件，请先确认它的来源。");
            WriteBootstrap(ini,true);
            return "已将 AzurLua 引导绑定到当前管理器。"+Environment.NewLine+Check();
        }
        public void Launch() { if(!File.Exists(Config.Launcher))throw new Exception("请选择有效的启动器 EXE。");Process.Start(new ProcessStartInfo(Config.Launcher){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(Config.Launcher)}); }
        public Dictionary<string,string> ReadOptions(Mod mod) {
            string file=Path.Combine(Root,"config",mod.Id+".ini");var result=new Dictionary<string,string>();
            if(File.Exists(file))foreach(string raw in ReadShared(file).Split(new[]{"\r\n","\n"},StringSplitOptions.None)){
                string line=raw.Trim();int at=line.IndexOf('=');if(at>0&&!line.StartsWith(";")&&!line.StartsWith("#"))result[line.Substring(0,at).Trim()]=line.Substring(at+1).Trim();
            }return result;
        }
        public HeroEntry[] ReadHeroCatalog() {
            string file=Path.Combine(Root,"state","trial.party","catalog.json");if(!File.Exists(file))return new HeroEntry[0];
            var data=Json.Deserialize<HeroCatalog>(ReadShared(file));return data==null||data.heroes==null?new HeroEntry[0]:data.heroes;
        }
        public void SetUidDisplay(Mod mod,string mode,string value){
            var saved=ReadOptions(mod);SetUidDisplay(mod,mode,value,saved.ContainsKey("name_enabled")&&saved["name_enabled"]=="true",saved.ContainsKey("custom_name")?saved["custom_name"]:"");
        }
        public void SetUidDisplay(Mod mod,string mode,string value,bool replaceName,string displayName){
            if(mode!="original"&&mode!="hide"&&mode!="custom")throw new Exception("未知 UID 显示模式。");
            value=value??"";
            if(mode=="custom"&&(value.Length<1||value.Length>20||value.Any(c=>c<'0'||c>'9')))throw new Exception("自定义 UID 需为 1–20 位数字。");
            displayName=displayName??"";
            if(replaceName&&(String.IsNullOrWhiteSpace(displayName)||displayName.Length>32||displayName.Any(c=>Char.IsControl(c)||c=='<'||c=='>')))throw new Exception("显示名称需为 1–32 个字符，不能包含换行或格式标签。");
            var options=ReadOptions(mod);options["mode"]=mode;if(mode=="custom")options["custom_uid"]=value;options["name_enabled"]=replaceName?"true":"false";if(replaceName)options["custom_name"]=displayName;SaveOptions(mod,options);
        }
        public SkinEntry[] ReadSkinCatalog(){string file=Path.Combine(Root,"state","wardrobe.local","catalog.json");if(!File.Exists(file))return new SkinEntry[0];var data=Json.Deserialize<SkinCatalog>(ReadShared(file));return data==null||data.skins==null?new SkinEntry[0]:data.skins;}
        public VehicleEntry[] ReadVehicleCatalog(){string file=Path.Combine(Root,"state","vehicle.local","catalog.json");if(!File.Exists(file))return new VehicleEntry[0];var data=Json.Deserialize<VehicleCatalog>(ReadShared(file));return data==null||data.schema!=1||data.vehicles==null?new VehicleEntry[0]:data.vehicles.Where(x=>x!=null&&x.id>0).ToArray();}
        public void VehicleCommand(Mod mod,string action,int vehicle){
            if(action!="ride"&&action!="leave")throw new Exception("未知载具操作。");
            if(action=="ride"&&!ReadVehicleCatalog().Any(x=>x.id==vehicle&&x.local_available))throw new Exception("请选择模型已在本地的载具。");
            var options=ReadOptions(mod);if(action=="ride")options["vehicle_id"]=vehicle.ToString(System.Globalization.CultureInfo.InvariantCulture);options["action"]=action;options["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,options);
        }
        public void WardrobeCommand(Mod mod,string action,int hero,int skin){
            if(action!="apply"&&action!="restore")throw new Exception("未知装扮操作。");
            if(action=="apply"&&(hero<=0||skin<=0))throw new Exception("请选择角色及装扮。");
            var values=ReadOptions(mod);if(action=="apply"){values["hero_id"]=hero.ToString();values["clothing_id"]=skin.ToString();}values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,values);
        }
        public RosterCatalog ReadRoster() {
            string file=Path.Combine(Root,"state","trial.party","roster.json");
            if(!File.Exists(file))return new RosterCatalog{slots=new RosterSlot[0]};
            var data=Json.Deserialize<RosterCatalog>(ReadShared(file));
            return data==null||data.slots==null?new RosterCatalog{slots=new RosterSlot[0]}:data;
        }
        public void TrialCommand(Mod mod,string action,int hero,int level,int slot) {
            if(action!="apply"&&action!="restore"&&action!="prepare")throw new Exception("未知试用操作。");
            if(hero<=0||level<1||level>100||slot<0||slot>3)throw new Exception("角色、等级或队伍位置无效（等级范围 1～100）。");
            var values=ReadOptions(mod);values.Remove("mode");values["hero_id"]=hero.ToString();values["level"]=level.ToString();values["slot"]=slot.ToString();
            values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,values);
        }
        public TeamRuntime ReadTeamRuntime(){string file=Path.Combine(Root,"state","trial.party","team.json");return File.Exists(file)?Json.Deserialize<TeamRuntime>(ReadShared(file)):null;}
        public BuildCatalog ReadBuildCatalog(){string file=Path.Combine(Root,"state","trial.party","loadouts.json");var data=File.Exists(file)?Json.Deserialize<BuildCatalog>(ReadShared(file)):null;return data??new BuildCatalog{heroes=new HeroBuild[0],equipment=new EquipmentEntry[0]};}
        public TeamChoice ReadTrialBuild(Mod mod,int slot){
            var v=ReadOptions(mod);Func<string,int,int> get=(key,fallback)=>{int n;return v.ContainsKey(key)&&Int32.TryParse(v[key],out n)?n:fallback;};string p="slot_"+slot+"_";
            var item=new TeamChoice{slot=slot,rank=get(p+"rank",1),grade=get(p+"grade",0),gear_mode=v.ContainsKey(p+"gear_mode")?v[p+"gear_mode"]:"inherit"};
            for(int i=0;i<5;i++){string e=p+"gear_"+(i+1)+"_";item.equipment[i]=new EquipmentChoice{config_id=get(e+"id",0),owned_guid=get(e+"guid",0),level=get(e+"level",0),quality=get(e+"quality",5)};}return item;
        }
        public TrialHotkey ReadTrialHotkey(Mod mod){return ReadHotkey(mod,119);}
        public TrialHotkey ReadHotkey(Mod mod,int fallback){var values=ReadOptions(mod);int key;var binding=new TrialHotkey{key=values.ContainsKey("hotkey_vk")&&Int32.TryParse(values["hotkey_vk"],out key)?key:fallback,control=values.ContainsKey("hotkey_ctrl")&&values["hotkey_ctrl"]=="true",alt=values.ContainsKey("hotkey_alt")&&values["hotkey_alt"]=="true",shift=values.ContainsKey("hotkey_shift")&&values["hotkey_shift"]=="true"};try{binding.Validate();return binding;}catch{return new TrialHotkey{key=fallback};}}
        public FirstPersonOptions ReadFirstPerson(Mod mod){
            var values=ReadOptions(mod);Func<string,double,double> number=(key,fallback)=>{double n;return values.ContainsKey(key)&&Double.TryParse(values[key],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)&&!Double.IsNaN(n)&&!Double.IsInfinity(n)?n:fallback;};
            return new FirstPersonOptions{fov=number("fov",75),height_offset=number("height_offset",.12),forward_offset=number("forward_offset",.16),stable_head=!values.ContainsKey("stable_head")||values["stable_head"]=="true"||values["stable_head"]=="1"};
        }
        public void SaveFirstPerson(Mod mod,FirstPersonOptions options,TrialHotkey binding,string action){
            if(action!=null&&action!="apply"&&action!="restore")throw new Exception("未知第一人称操作。");var values=ReadOptions(mod);
            if(action!="restore"){
                if(options==null||binding==null||new[]{options.fov,options.height_offset,options.forward_offset}.Any(x=>Double.IsNaN(x)||Double.IsInfinity(x))||options.fov<50||options.fov>110||options.height_offset<-.3||options.height_offset>.5||options.forward_offset<-.2||options.forward_offset>.3)throw new Exception("视野范围为 50～110 度，机位高度为 -0.30～0.50 米，前移为 -0.20～0.30 米。");
                binding.Validate();var trial=ReadTrialHotkey(new Mod{Id="trial.party"});bool active;Config.Enabled.TryGetValue("trial.party",out active);
                if(active&&binding.key==trial.key&&binding.control==trial.control&&binding.alt==trial.alt&&binding.shift==trial.shift)throw new Exception("此快捷键已用于试用编队，请选择其他按键。");
                Func<double,string> text=n=>n.ToString("R",System.Globalization.CultureInfo.InvariantCulture);values["fov"]=text(options.fov);values["height_offset"]=text(options.height_offset);values["forward_offset"]=text(options.forward_offset);values["stable_head"]=options.stable_head?"true":"false";
                values["hotkey_vk"]=binding.key.ToString();values["hotkey_ctrl"]=binding.control?"true":"false";values["hotkey_alt"]=binding.alt?"true":"false";values["hotkey_shift"]=binding.shift?"true":"false";
            }
            if(action!=null){values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");}SaveOptions(mod,values);
        }
        public void SaveTrialTeam(Mod mod,TeamChoice[] slots,TrialHotkey hotkey,string action){
            if(slots==null||slots.Length!=3||slots.Select(x=>x.slot).Distinct().Count()!=3||slots.Any(x=>x.slot<0||x.slot>2||x.hero_id<0||x.level<1||x.level>100))throw new Exception("请为三个位置设置有效角色和等级（1～100）。");
            var selected=slots.Where(x=>x.hero_id>0).ToArray();if(selected.Select(x=>x.hero_id).Distinct().Count()!=selected.Length)throw new Exception("三个位置请选择不同的试用角色。");
            if(action!=null&&action!="apply")throw new Exception("未知编队操作。");hotkey.Validate();
            bool cameraActive;if(Config.Enabled.TryGetValue("camera.firstperson",out cameraActive)&&cameraActive){var cameraKey=ReadHotkey(new Mod{Id="camera.firstperson"},118);if(hotkey.key==cameraKey.key&&hotkey.control==cameraKey.control&&hotkey.alt==cameraKey.alt&&hotkey.shift==cameraKey.shift)throw new Exception("此快捷键已用于第一人称视角，请选择其他按键。");}
            var catalog=ReadBuildCatalog();
            foreach(var item in slots){
                if(item.rank<0||item.rank>12||item.grade<0||item.grade>6||!(new[]{"inherit","none","custom"}.Contains(item.gear_mode))||item.equipment==null||item.equipment.Length!=5)throw new Exception("临阶度、定弦或装备配置无效。");
                var hero=(catalog.heroes??new HeroBuild[0]).FirstOrDefault(x=>x.id==item.hero_id);
                if(hero!=null&&(!(hero.ranks??new BuildStep[0]).Any(x=>x.value==item.rank)||!(hero.grades??new BuildStep[0]).Any(x=>x.value==item.grade)))throw new Exception("所选临阶度或定弦不在该角色的本地配置中。");
                for(int i=0;i<5;i++){var e=item.equipment[i];if(e==null||e.config_id<0||e.owned_guid<0||e.owned_guid>=2000000000||e.level<0||e.level>100||e.quality<1||e.quality>5)throw new Exception("装备等级或品质无效。");
                    if(item.hero_id>0&&item.gear_mode=="custom"&&e.config_id>0){var entry=(catalog.equipment??new EquipmentEntry[0]).FirstOrDefault(x=>x.config_id==e.config_id&&x.owned_guid==e.owned_guid&&x.type==i+1);if(entry==null||e.level>entry.max_level)throw new Exception("装备已变化或超过本地等级上限，请重新选择。");}
                }
            }
            var values=ReadOptions(mod);values["team_schema"]="2";
            foreach(var item in slots){string p="slot_"+item.slot+"_";values[p+"hero"]=item.hero_id.ToString();values[p+"level"]=item.level.ToString();values[p+"rank"]=item.rank.ToString();values[p+"grade"]=item.grade.ToString();values[p+"gear_mode"]=item.gear_mode;for(int i=0;i<5;i++){var e=item.equipment[i];string key=p+"gear_"+(i+1)+"_";values[key+"id"]=e.config_id.ToString();values[key+"guid"]=e.owned_guid.ToString();values[key+"level"]=e.level.ToString();values[key+"quality"]=e.quality.ToString();}}
            values["hotkey_vk"]=hotkey.key.ToString();values["hotkey_ctrl"]=hotkey.control?"true":"false";values["hotkey_alt"]=hotkey.alt?"true":"false";values["hotkey_shift"]=hotkey.shift?"true":"false";
            if(selected.Length>0){values["hero_id"]=selected[0].hero_id.ToString();values["level"]=selected[0].level.ToString();values["slot"]=selected[0].slot.ToString();}
            if(action!=null){values["action"]=action;values["revision"]=Guid.NewGuid().ToString("N");}SaveOptions(mod,values);
        }
        public void RestoreTrialTeam(Mod mod){var values=ReadOptions(mod);values["action"]="restore";values["revision"]=Guid.NewGuid().ToString("N");SaveOptions(mod,values);}
        public void SaveOptions(Mod mod,Dictionary<string,string> values) {
            var ini=new StringBuilder("[options]\r\n");foreach(var p in values.OrderBy(x=>x.Key)){
                if(!Id(p.Key)||p.Value.IndexOfAny(new[]{'\r','\n','\0'})>=0)throw new Exception("配置键或值无效。");ini.Append(p.Key+"="+p.Value+"\r\n");
            }
            Directory.CreateDirectory(Path.Combine(Root,"config"));string file=Path.Combine(Root,"config",mod.Id+".ini");Write(file,ini.ToString(),Encoding.Unicode);WritePrivateProfileString(null,null,null,file);
        }
    }
}
