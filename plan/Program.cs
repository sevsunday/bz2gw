using CfgLexer;
using CoenM.ImageHash.HashAlgorithms;
using HtmlAgilityPack;
using IniParser;
using IniParser.Model;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using nQuant;
using SixLabors.ImageSharp;
using Sprache;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Configuration;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Numerics;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Policy;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using WinSCP;
using Image = System.Drawing.Image;
using Rectangle = System.Drawing.Rectangle;

namespace GenerateMultiplayerDataExtract
{
    class Program
    {
        static bool DoBZ98R = true;
        static bool DoBZCC = true;
        static bool DoUpload = true;

        // speed
        static bool RehashEstablishedImagesBZ98R = true; // normally true
        static bool RehashEstablishedImagesBZCC = true; // normally true
        static bool WorkshopCheckEnabled = true; // normally true

        // force data rebuilding
        static bool ForceRegenerateBZ98RPHash = false; // normally false
        static bool ForceRegenerateBZCCMapJson = false; // normally false
        static bool ForceRegenerateBZCCDes = false; // normally false

        static string BZ98R_Workshop;
        static string BZ98R_InstallPath;
        static string BZ98R_BZCP_Maplist;
        static List<(string Path, string ModID)> BZ98R_Paths;
        static string[] BZ98R_Langs;

        static string BZCC_Workshop;
        static string BZCC_InstallPath;

        static Encoding wind1251 = Encoding.GetEncoding(1251);
        static Encoding wind1252 = Encoding.GetEncoding(1252);

        private static Regex IsUrl = new Regex("^https?:\\\\", RegexOptions.IgnoreCase);
        //private WebClient client = new WebClient();
        static WuQuantizer quantizer = new WuQuantizer();

        private static Regex luaRequireDetector = new Regex(@"^\s*^(?!--).*?(?<var>[a-zA-Z][a-zA-Z0-9]*)\s*=\s*require\s*\(\s*(?<string>(""[^""]+""|'[^']+'))\s*\)");

        private static Regex DiscordInvite = new Regex(@"(https?:\/\/|http?:\/\/)?(www.)?(discord.(gg|io|me|li)|discordapp.com\/invite|discord.com\/invite)\/[^\s\/]+?(?=\b)");
        static string CleanPathForOutput(string path)
        {
            return path?.Replace(BZCC_InstallPath, "@rootdir")
                       ?.Replace(BZCC_Workshop, "@workshop")
                       ?.Replace(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Battlezone Combat Commander"), "@mydocsdir")
                       ?.ToLowerInvariant();
        }

        static string LookupAssetCachePath(JObject AssetCache, string path)
        {
            string[] partPaths = path.Split('/', '\\');
            
            // folder/file doesn't exist
            if (!AssetCache.ContainsKey(partPaths[0]))
                return null;

            // we are at the end of the path so we must have a file (assuming no one is asking for something stupid making us crash)
            if (partPaths.Length == 1)
                return AssetCache[partPaths[0]].Value<string>();

            // we're not at the end and we exist in the tree so let's dive into the next folder
            JObject Child = AssetCache[partPaths[0]].Value<JObject>();
            return LookupAssetCachePath(Child, string.Join(Path.DirectorySeparatorChar.ToString(), partPaths.Skip(1)));
        }

        static void AddAssetCachePath(JObject AssetCache, string path, string hashFile)
        {
            string[] partPaths = path.Split('/', '\\');
            if(partPaths.Length == 1)
            {
                AssetCache[partPaths[0]] = hashFile;
                return;
            }
            if (!AssetCache.ContainsKey(partPaths[0]))
                AssetCache[partPaths[0]] = new JObject();

            JObject Child = AssetCache[partPaths[0]].Value<JObject>();
            AddAssetCachePath(Child, string.Join(Path.DirectorySeparatorChar.ToString(), partPaths.Skip(1)), hashFile);
        }

        static void SaveAssetCache(JObject AssetCache, string path)
        {
            string json = AssetCache.ToString(Formatting.Indented);
            File.WriteAllText(path + ".tmp", json);
            File.Delete(path);
            File.Move(path + ".tmp", path);
        }

        static string GetFileHash(string file)
        {
            using (SHA256 sha256Hash = SHA256.Create())
            using (FileStream fs = File.Open(file, FileMode.Open))
                return BitConverter.ToString(sha256Hash.ComputeHash(fs)).Replace("-", string.Empty).ToLowerInvariant();
        }
        static string GetFileHash(Stream stream)
        {
            using (SHA256 sha256Hash = SHA256.Create())
                return BitConverter.ToString(sha256Hash.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
        }

        static string GetStringHash(string data)
        {
            using (SHA256 sha256Hash = SHA256.Create())
                return BitConverter.ToString(sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(data))).Replace("-", string.Empty).ToLowerInvariant();
        }

        static void Main(string[] args)
        {
            //string WD = Directory.GetCurrentDirectory();

            if (DoBZ98R)
            {
                if (!Directory.Exists(Path.Combine("out", "bz98r")))
                    Directory.CreateDirectory(Path.Combine("out", "bz98r"));

                if (!Directory.Exists(Path.Combine("out", "bz98r", "mods")))
                    Directory.CreateDirectory(Path.Combine("out", "bz98r", "mods"));

                if (!File.Exists(Path.Combine("out", "bz98r", "assets.json")))
                    File.WriteAllText(Path.Combine("out", "bz98r", "assets.json"), @"{}");
                JObject AssetCache = JObject.Parse(File.ReadAllText(Path.Combine("out", "bz98r", "assets.json")));

                //HashSet<string> KnownFiles = Directory.EnumerateFiles(Path.Combine("out", "bz98r"), "*", SearchOption.AllDirectories).Select(dr => dr.Substring(WD.Length)).ToHashSet();
                HashSet<string> KnownFiles = Directory.EnumerateFiles(Path.Combine("out", "bz98r"), "*", SearchOption.AllDirectories).ToHashSet();
                KnownFiles.Remove(Path.Combine("out", "bz98r", "getdata.php"));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "getdata2.php"));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "bzcp.php"));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "netveh.json"));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "nomap.png"));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "audit.json"));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "assets.json"));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "mods", "0", "mod.json"));

                BZ98R_Workshop = ConfigurationManager.AppSettings[$"BZ98R_Workshop"];
                BZ98R_InstallPath = ConfigurationManager.AppSettings[$"BZ98R_InstallPath"];
                BZ98R_BZCP_Maplist = ConfigurationManager.AppSettings[$"BZ98R_BZCP_Maplist"];
                BZ98R_Paths = ConfigurationManager.AppSettings[$"BZ98R_Paths"].Split(';').Select(dr => (Path.Combine(BZ98R_InstallPath, dr), "0")).ToList();
                BZ98R_Langs = ConfigurationManager.AppSettings[$"BZ98R_Langs"].Split(';');

                Dictionary<string, Dictionary<string, MapData>> MapDataGlobal = new Dictionary<string, Dictionary<string, MapData>>();
                // note, the below still needs data IDENTICAL to stock culled
                //Dictionary<string, Dictionary<string, Vehicle>> VehiclesGlobal = new Dictionary<string, Dictionary<string, Vehicle>>();
                //HashSet<string> DefaultMapVehicles = new HashSet<string>();

                //MapDataGlobal["0"] = new Dictionary<string, MapData>();
                //VehiclesGlobal["0"] = new Dictionary<string, Vehicle>();

                JObject MapData = JObject.Parse(File.ReadAllText("bz98r_stock_maps.json"));
                JObject MapOverride = JObject.Parse(File.ReadAllText("bz98r_map_override.json"));
                JObject FilterBakes = JObject.Parse(File.ReadAllText("bz98r_filter_bake.json"));
                Regex[] WhitelistPatterns = File.ReadAllLines("bz98r_whitelist.txt").Select(dr => new Regex(dr)).ToArray();
                string[] BZ98R_shells = File.ReadAllLines("bz98r_shell.txt").Where(dr => !dr.StartsWith("//")).ToArray();
                string[] BZ98R_reticles = File.ReadAllLines("bz98r_reticle.txt");
                JObject Factions = JObject.Parse(File.ReadAllText("bz98r_factions.json"));

                string MapDataFileStock = Path.Combine("out", "bz98r", "mods", "0", $"maps.json");
                if (File.Exists(MapDataFileStock))
                {
                    try
                    {
                        MapDataGlobal["0"] = JsonConvert.DeserializeObject<Dictionary<string, MapData>>(File.ReadAllText(MapDataFileStock));
                    }
                    catch { }
                }
                if (!MapDataGlobal.ContainsKey("0"))
                    MapDataGlobal["0"] = new Dictionary<string, MapData>();

                {
                    string filepath = GetFileBZ98R(BZ98R_Paths, "netveh.odf", out _, out string mod_id_v, null);
                    if (filepath != null)
                    {
                        string hashedNetVehFileLookup = $"{mod_id_v}\\netveh.odf";
                        MicroVehicle[] vehicles = GetVehicleList(filepath, Factions, mod_id_v);
                        string JSON = JsonConvert.SerializeObject(vehicles, Formatting.None);
                        string Hash = GetStringHash(JSON);
                        string HashedPath = Path.Combine("out", "bz98r", "assets", $"{Hash}.json");
                        AddAssetCachePath(AssetCache, hashedNetVehFileLookup, $"{Hash}.json");
                        if (!File.Exists(HashedPath))
                            File.WriteAllText(HashedPath, JSON);
                        //SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));
                        KnownFiles.Remove(HashedPath);
                        foreach (MicroVehicle v in vehicles)
                        {
                            foreach (string lang in BZ98R_Langs)
                            {
                                string descriptionFilepath = GetFileBZ98R(BZ98R_Paths, v.des, out bool used_lang, out string mod_id_d, lang);
                                if (descriptionFilepath != null)
                                {
                                    string hashedDesFileLookup = used_lang ? $"{mod_id_d}\\{lang}\\{v.des}" : $"{mod_id_d}\\{v.des}"; // we should *never* see a language here, but adding this just in case, we might extend the game or something
                                    byte[] rawDES = File.ReadAllBytes(descriptionFilepath);
                                    string DES = lang == "ru" ? wind1251.GetString(rawDES).Trim() : wind1252.GetString(rawDES).Trim();
                                    string vHash = GetStringHash(DES);
                                    string vHashedPath = Path.Combine("out", "bz98r", "assets", $"{vHash}.des");
                                    AddAssetCachePath(AssetCache, hashedDesFileLookup, $"{vHash}.des");
                                    if (!File.Exists(vHashedPath))
                                        File.WriteAllText(vHashedPath, DES);
                                    //SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));
                                    KnownFiles.Remove(vHashedPath);
                                }
                            }
                        }
                    }
                }
                //{
                //    Dictionary<string, Vehicle> Vehicles = GetUnitList(BZ98R_Paths, "netveh.odf");
                //    foreach (var x in Vehicles)
                //    {
                //        //Console.WriteLine($"{x.Key}\t{x.Value.Name}\t{string.Join(";", x.Value.Description.Select(dx => dx.Key + ":" + dx.Value.Replace("\r\n", "\\r\\n")))}");
                //        if (!VehiclesGlobal["0"].ContainsKey(x.Key)) VehiclesGlobal["0"][$"0:{x.Key.ToLowerInvariant()}"] = new Vehicle(x.Value.Name, "0", new Dictionary<string, FileAndContents>());
                //        foreach (var y in x.Value.Description)
                //        {
                //            if (!VehiclesGlobal["0"][$"0:{x.Key.ToLowerInvariant()}"].Description.ContainsKey(y.Key))
                //                VehiclesGlobal["0"][$"0:{x.Key.ToLowerInvariant()}"].Description[y.Key] = y.Value;
                //        }
                //
                //        DefaultMapVehicles.Add(x.Key.ToLowerInvariant());
                //    }
                //}
                foreach (var prop in MapData.Properties())
                {
                    if (MapDataGlobal["0"].ContainsKey(prop.Name.ToLowerInvariant()))
                    {
                        // does this ever happen? probably not
                        var mapData = MapDataGlobal["0"][prop.Name.ToLowerInvariant()];
                        mapData.Min = prop.Value["min"].Value<int>();
                        mapData.Max = prop.Value["max"].Value<int>();
                        mapData.Type = prop.Value["type"].Value<string>();
                        mapData.CustomType = null;
                        mapData.CustomTypeName = null;
                        mapData.Title = prop.Value["title"].Value<string>();
                        mapData.ParentType = "multiplayer";
                        mapData.Flags = null;

                        mapData.MissionDll = prop.Value["mission_dll"].Value<string>();
                        mapData.BZCP_Ignore = false;
                        mapData.BZCP_Filters = null;
                        mapData.BZCP_TypeFix = null;
                        mapData.BZCP_TypeOverride = null; // prop.Value["bzcp_type_override"]?.Value<string>();
                        mapData.BZCP_Auto_TypeFix = prop.Value["bzcp_auto_type_fix"]?.Value<string>();
                        mapData.BZCP_Auto_TypeOverride = prop.Value["bzcp_auto_type_override"]?.Value<string>();
                        mapData.BZCP_image_richpresence = prop.Value["image_richpresence"]?.Value<string>();
                    }
                    else
                    {
                        MapDataGlobal["0"][prop.Name.ToLowerInvariant()] = new MapData(
                            Min: prop.Value["min"].Value<int>(),
                            Max: prop.Value["max"].Value<int>(),
                            Type: prop.Value["type"].Value<string>(),
                            CustomType: null,
                            CustomTypeName: null,
                            Title: prop.Value["title"].Value<string>(),
                            Vehicles: new HashSet<string>(),
                            ParentType: "multiplayer",
                            Flags: null,

                            MissionDll: prop.Value["mission_dll"].Value<string>(),
                            Ignore: false,
                            Filters: null,
                            TypeFix: null,
                            TypeOverride: null, // prop.Value["bzcp_type_override"]?.Value<string>(),
                            AutoTypeFix: prop.Value["bzcp_auto_type_fix"]?.Value<string>(),
                            AutoTypeOverride: prop.Value["bzcp_auto_type_override"]?.Value<string>(),
                            ImageRichpresence: prop.Value["image_richpresence"]?.Value<string>()
                        );
                    }

                    //MapDataGlobal["0"][prop.Name.ToLowerInvariant()] = new MapData(Min: prop.Value["min"].Value<int>(), Max: prop.Value["max"].Value<int>(), Type: prop.Value["type"].Value<string>(), CustomType: null, CustomTypeName: null, Title: prop.Value["title"].Value<string>(), Vehicles: new HashSet<string>(), ParentType: "multiplayer", Flags: null);
                    //Dictionary<string, Vehicle> Vehicles = GetUnitList(BZ98R_Paths, $"{prop.Name}.vxt");
                    //foreach (var x in Vehicles)
                    //{
                    //    //Console.WriteLine($"{x.Key}\t{x.Value.Name}\t{string.Join(";", x.Value.Description.Select(dx => dx.Key + ":" + dx.Value.Replace("\r\n", "\\r\\n")))}");
                    //    if (!VehiclesGlobal["0"].ContainsKey(x.Key)) VehiclesGlobal["0"][$"0:{x.Key.ToLowerInvariant()}"] = new Vehicle(x.Value.Name, "0", new Dictionary<string, FileAndContents>());
                    //    foreach (var y in x.Value.Description)
                    //    {
                    //        if (!VehiclesGlobal["0"][$"0:{x.Key.ToLowerInvariant()}"].Description.ContainsKey(y.Key))
                    //            VehiclesGlobal["0"][$"0:{x.Key.ToLowerInvariant()}"].Description[y.Key] = y.Value;
                    //    }
                    //    MapDataGlobal["0"][prop.Name.ToLowerInvariant()].Vehicles.Add(x.Key.ToLowerInvariant());
                    //}

                    string mapImageFolder = Path.Combine("out", "bz98r", "mods", "0");
                    //string oldMapImageFilename = Path.Combine(mapImageFolder, prop.Name.ToLowerInvariant() + ".png"); // depricate
                    string mapImageFilename = Path.Combine(mapImageFolder, $"map_{prop.Name.ToLowerInvariant()}.png");
                    string hashedMapImageFileLookup = $"0\\{prop.Name.ToLowerInvariant()}.bmp";
                    string hashedMapImageFile = LookupAssetCachePath(AssetCache, hashedMapImageFileLookup);
                    string OutFile = hashedMapImageFile != null ? Path.Combine("out", "bz98r", "assets", hashedMapImageFile) : null;

                    //if (File.Exists(oldMapImageFilename))
                    //    File.Move(oldMapImageFilename, mapImageFilename);
                    if (!Directory.Exists(mapImageFolder))
                        Directory.CreateDirectory(mapImageFolder);
                    string AssetImage = GetFileBZ98R(BZ98R_Paths, $"{prop.Name}.bmp", out _, out _);
                    if ((!File.Exists(OutFile) || hashedMapImageFile == null || RehashEstablishedImagesBZ98R) && File.Exists(AssetImage))
                    {
                        using (MemoryStream output = new MemoryStream())
                        {
                            using (Image mapPreview = Image.FromFile(AssetImage))
                            using (Bitmap mapPreview2 = new Bitmap(mapPreview))
                            using (var quantized = quantizer.QuantizeImage(mapPreview2))
                            {
                                quantized.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                            }

                            output.Position = 0;
                            string Hash = GetFileHash(output);
                            output.Position = 0;
                            string HashedPath = Path.Combine("out", "bz98r", "assets", $"{Hash}.png");
                            AddAssetCachePath(AssetCache, hashedMapImageFileLookup, $"{Hash}.png");
                            if (!File.Exists(HashedPath))
                                using (FileStream fs = File.OpenWrite(HashedPath))
                                    output.CopyTo(fs);
                            //SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));
                            KnownFiles.Remove(HashedPath);
                        }
                    }
                    else if (OutFile != null)
                    {
                        KnownFiles.Remove(OutFile);
                    }
                    // kill this code later
                    if (!File.Exists(mapImageFilename) || (new FileInfo(AssetImage).LastWriteTimeUtc != new FileInfo(mapImageFilename).LastWriteTimeUtc))
                    {
                        try
                        {
                            using (Image mapPreview = Image.FromFile(AssetImage))
                            using (Bitmap mapPreview2 = new Bitmap(mapPreview))
                            using (var quantized = quantizer.QuantizeImage(mapPreview2))
                            {
                                quantized.Save(mapImageFilename, System.Drawing.Imaging.ImageFormat.Png);
                            }
                            //mapPreview.Save(mapImageFilename, System.Drawing.Imaging.ImageFormat.Png);

                            new FileInfo(mapImageFilename).LastWriteTimeUtc = new FileInfo(AssetImage).LastWriteTimeUtc;
                        }
                        catch { }
                    }
                    KnownFiles.Remove(mapImageFilename);
                    
                    {
                        string HeightMapFile = GetFileBZ98R(BZ98R_Paths, $"{prop.Name}.hg2", out _, out _);
                        string MapDataFile = Path.Combine("out", "bz98r", "mods", "0", $"maps.json");
                        if (HeightMapFile != null) {
                            if(  MapDataGlobal["0"][prop.Name.ToLowerInvariant()].pHash == null // pHash is unknown
                                || ForceRegenerateBZ98RPHash
                              //|| !File.Exists(MapDataFile) // destination file doesn't exist (should happen when pHash is unknown though
                                || (new FileInfo(HeightMapFile).LastWriteTimeUtc > new FileInfo(MapDataFile).LastWriteTimeUtc.AddDays(-1))) // HG2 is newwer than data export file
                            {
                                try
                                {
                                    MapDataGlobal["0"][prop.Name.ToLowerInvariant()].pHash = GeneratePerceptualHashFromHG2(HeightMapFile);
                                }
                                catch { }
                            }
                        }
                    }
                }

                // attempt hotfix for map data getting way out of date
                if (MapDataGlobal.ContainsKey("0"))
                {
                    string mapDataPath = Path.Combine("out", "bz98r", "mods", "0", "maps.json");
                    string MapsJsonData = null;
                    if (File.Exists(mapDataPath))
                        MapsJsonData = File.ReadAllText(mapDataPath);
                    string MapsJsonDataNew = JsonConvert.SerializeObject(MapDataGlobal["0"]);
                    if (MapsJsonDataNew != MapsJsonData)
                    {
                        File.WriteAllText(Path.Combine("out", "bz98r", "mods", "0", $"maps.json"), MapsJsonDataNew);
                        KnownFiles.Remove(Path.Combine("out", "bz98r", "mods", "0", $"maps.json"));
                    }
                }

                foreach (string dir in Directory.EnumerateDirectories(BZ98R_Workshop))
                {
                    string ModID = Path.GetFileName(dir);

                    //if (ModID != "3352579555") continue;

                    Console.WriteLine($"BZ98R\t{ModID}");

                    string SpecialModName = null;
                    string SpecialModName2 = null;
                    HashSet<string> MapNames = new HashSet<string>();
                    HashSet<string> Dependencies = new HashSet<string>();
                    HashSet<string> LuaFiles = new HashSet<string>();
                    HashSet<string> ModTypes = new HashSet<string>();
                    bool? whitelist = null;
                    bool hasMusicOverride = false;
                    bool hasSfxOverride = false;
                    bool hasTextureOverride = false;
                    bool hasShell = false;
                    bool hasReticle = false;

                    Dictionary<string, Dictionary<string, int>> VehicleValueCountDes = new Dictionary<string, Dictionary<string, int>>();
                    Dictionary<string, Dictionary<string, int>> VehicleValueCountName = new Dictionary<string, Dictionary<string, int>>();
                    Dictionary<string, Dictionary<string, MicroVehicle>> VehicleValueByMap = new Dictionary<string, Dictionary<string, MicroVehicle>>();

                    string MapDataFile = Path.Combine("out", "bz98r", "mods", ModID, $"maps.json");

                    if (File.Exists(MapDataFile))
                    {
                        try
                        {
                            MapDataGlobal[ModID] = JsonConvert.DeserializeObject<Dictionary<string, MapData>>(File.ReadAllText(MapDataFile));
                        }
                        catch { }
                    }

                    bool has_odfs = Directory.EnumerateFiles(dir, "*.odf", SearchOption.AllDirectories).Any();

                    foreach (string modINI in Directory.EnumerateFiles(dir, "*.ini", SearchOption.AllDirectories))
                    {
                        string MapFile = Path.GetFileNameWithoutExtension(modINI);
                        string mapType = GetIniValue(modINI, "WORKSHOP", "mapType")?.Split(',')[0]?.Trim();
                        if (mapType == "campaign")
                        {
                            ModTypes.Add(mapType);

                            string missionName = GetIniValue(modINI, "DESCRIPTION", "missionName");
                            string ModManager_NameOverride = GetIniValue(modINI, "MODMANAGER", "name");

                            // since we're not maps, hard override
                            SpecialModName2 = missionName;

                            if (!string.IsNullOrWhiteSpace(ModManager_NameOverride))
                                SpecialModName = ModManager_NameOverride;

                            for (int i = 1; ; i++)
                            {
                                string MISSION_missionName = GetIniValue(modINI, $"MISSION{i}", "missionName");
                                string MISSION_missionBZN = GetIniValue(modINI, $"MISSION{i}", "missionBZN");

                                if (string.IsNullOrEmpty(MISSION_missionBZN))
                                    break;

                                /*if (!MapDataGlobal.ContainsKey(ModID))
                                    MapDataGlobal[ModID] = new Dictionary<string, MapData>();

                                MapDataGlobal[ModID][MapFile.ToLowerInvariant()] = new MapData(
                                    Min: int.Parse(minPlayers),
                                    Max: int.Parse(maxPlayers),
                                    Type: gameType,
                                    CustomType: customGameType,
                                    CustomTypeName: customGameTypeName,
                                    Title: missionName,
                                    Vehicles: new HashSet<string>());*/

                                string MapLua = $"{Path.GetFileNameWithoutExtension(MISSION_missionBZN).ToLowerInvariant()}.lua";
                                if (File.Exists(Path.Combine(dir, MapLua)))
                                    LuaFiles.Add(MapLua);
                            }

                            //MapNames.Add(missionName);

                            //string MapLua = $"{MapFile.ToLowerInvariant()}.lua";
                            //if (File.Exists(Path.Combine(dir, MapLua)))
                            //    LuaFiles.Add(MapLua);
                        }
                        else if (mapType == "instant_action")
                        {
                            ModTypes.Add(mapType);

                            string missionName = GetIniValue(modINI, "DESCRIPTION", "missionName");
                            string ModManager_NameOverride = GetIniValue(modINI, "MODMANAGER", "name");

                            // just hard-override for the hell of it even though we're a map, it's a pain to deal with this otherwise
                            SpecialModName2 = missionName;

                            if (!string.IsNullOrWhiteSpace(ModManager_NameOverride))
                                SpecialModName = ModManager_NameOverride;

                            //MapNames.Add(missionName);

                            string MapLua = $"{MapFile.ToLowerInvariant()}.lua";
                            if (File.Exists(Path.Combine(dir, MapLua)))
                                LuaFiles.Add(MapLua);
                        }
                        else if (mapType == "mod")
                        {
                            ModTypes.Add(mapType);

                            string missionName = GetIniValue(modINI, "DESCRIPTION", "missionName");
                            string ModManager_NameOverride = GetIniValue(modINI, "MODMANAGER", "name");

                            // since we're not maps, hard override
                            SpecialModName2 = missionName;

                            if (!string.IsNullOrWhiteSpace(ModManager_NameOverride))
                                SpecialModName = ModManager_NameOverride;

                            //MapNames.Add(missionName);

                            whitelist = true;
                            foreach (string modFile in Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly))
                            {
                                switch(Path.GetFileName(modFile).ToLowerInvariant())
                                {
                                    case "thumbs.db":
                                        continue;
                                }
                                if(!WhitelistPatterns.Any(dr => dr.IsMatch(modFile)))
                                {
                                    whitelist = false;
                                    break;
                                }
                            }

                            for (int i = 2; i < 17; i++)
                            {
                                string possibleMusicFile = Path.Combine(dir, $"{i:D2}.ogg");
                                if(File.Exists(possibleMusicFile))
                                {
                                    hasMusicOverride = true;
                                    break;
                                }    
                            }

                            foreach (string modFile in Directory.EnumerateFiles(dir, "*.wav", SearchOption.TopDirectoryOnly))
                            {
                                string wavFile = Path.GetFileName(modFile);
                                if (!string.IsNullOrWhiteSpace(GetFileBZ98R(BZ98R_Paths, wavFile, out _, out _)))
                                {
                                    hasSfxOverride = true;
                                    break;
                                }
                            }

                            hasShell = BZ98R_shells.Any(file => File.Exists(Path.Combine(dir, file)));
                            hasReticle = BZ98R_reticles.Any(file => File.Exists(Path.Combine(dir, file)));
                            hasTextureOverride = Directory.EnumerateFiles(dir, "*mod.material", SearchOption.TopDirectoryOnly).Any();
                            if (!hasTextureOverride)
                            {
                                foreach (string ddsFilePath in Directory.EnumerateFiles(dir, "*.dds", SearchOption.TopDirectoryOnly))
                                {
                                    string ddsFileName = Path.GetFileNameWithoutExtension(ddsFilePath).ToLowerInvariant();
                                    if (ddsFileName.StartsWith("av")
                                     || ddsFileName.StartsWith("ab")
                                     || ddsFileName.StartsWith("sv")
                                     || ddsFileName.StartsWith("sb")
                                     || ddsFileName.StartsWith("bv")
                                     || ddsFileName.StartsWith("bb")
                                     || ddsFileName.StartsWith("cv")
                                     || ddsFileName.StartsWith("cb")
                                     || ddsFileName.StartsWith("ap"))
                                    {
                                        hasTextureOverride = true;
                                        break;
                                    }
                                }
                            }

                            foreach (string luafile in Directory.EnumerateFiles(dir, "*.lua", SearchOption.TopDirectoryOnly))
                            {
                                LuaFiles.Add(Path.GetFileName(luafile));
                            }
                        }
                        else if (mapType == "multiplayer") // only list maps that are MP, would need logic to note map type if we list other maps
                        {
                            ModTypes.Add(mapType);

                            string missionName = GetIniValue(modINI, "DESCRIPTION", "missionName");
                            string minPlayers = GetIniValue(modINI, "MULTIPLAYER", "minPlayers");
                            string maxPlayers = GetIniValue(modINI, "MULTIPLAYER", "maxPlayers");
                            string gameType = GetIniValue(modINI, "MULTIPLAYER", "gameType");
                            string customGameType = GetIniValue(modINI, "COMMUNITYMETADATA", "customGameType");
                            string customGameTypeName = GetIniValue(modINI, "COMMUNITYMETADATA", "customGameTypeName");
                            string largeMapPreview = GetIniValue(modINI, "COMMUNITYMETADATA", "largeMapPreview");
                            string ModManager_NameOverride = GetIniValue(modINI, "MODMANAGER", "name");

                            bool BZCP_ignore = bool.Parse(GetIniValue(modINI, "BZCP", "ignore") ?? "false");
                            string BZCP_typeFix = GetIniValue(modINI, "BZCP", "typeFix");
                            string BZCP_typeOverride = GetIniValue(modINI, "BZCP", "typeOverride");
                            List<string> BZCP_filter = new List<string>();
                            for (int i = 1; ; i++)
                            {
                                string filter = GetIniValue(modINI, "BZCP", $"filter{i}");
                                if (string.IsNullOrWhiteSpace(filter))
                                    break;
                                BZCP_filter.Add(filter);
                            }
                            if (BZCP_filter.Count == 0)
                                BZCP_filter = null;
                            string BZCP_auto_typeFix = null;
                            string BZCP_auto_typeOverride = null;
                            string BZCP_image_richpresence = null;


                            // trim away fuckery where they prefix spaces
                            string oldMissionName = missionName.TrimEnd();
                            missionName = missionName.Trim();

                            HashSet<string> MapFlags = new HashSet<string>();

                            if (missionName != oldMissionName)
                            {
                                // "we think we own the game and our maps must come first so we break map sort because we're special"
                                MapFlags.Add("bad_namesort"); // DICKMOVE_FIX
                            }

                            if (!has_odfs)
                            {
                                MapFlags.Add("balance_stock");
                            }

                            string missionDll = null;

                            //if (gameType == "K" && string.IsNullOrWhiteSpace(customGameType))
                            { 
                                string BznFile = GetFileBZ98R(new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList(), $"{MapFile}.bzn", out _, out _);
                                if (BznFile != null)
                                {
                                    string[] lines = File.ReadAllLines(BznFile).Reverse().Take(5000).ToArray();
                                    for (int i = 0; i < lines.Length; i++)
                                    {
                                        if (lines[i].StartsWith("name = "))
                                        {
                                            missionDll = lines[i].Split('=')[1].Trim();
                                            if (gameType == "K") //&& string.IsNullOrWhiteSpace(customGameType))
                                            {
                                                switch (missionDll)
                                                {
                                                    case "MultDMMission":
                                                        break;
                                                    case "MultSTMission":
                                                        //gameType = "S";
                                                        BZCP_auto_typeFix = "S";
                                                        // "we think we own the game and our maps must be easy to find so we mislabel them because we're special"
                                                        MapFlags.Add("bad_type"); // DICKMOVE_FIX
                                                        break;
                                                    default:
                                                        break;
                                                }
                                            }
                                            break;
                                        }
                                    }
                                }
                            }

                            string MapLua = $"{MapFile.ToLowerInvariant()}.lua";
                            if (File.Exists(Path.Combine(dir, MapLua)))
                            {
                                LuaFiles.Add(MapLua);

                                if (File.ReadAllLines(Path.Combine(dir, MapLua)).Any(line => line.Contains("require(\"SBPScript\")")))
                                {
                                    // SBP map
                                    MapFlags.Add("sbp");
                                    string MapOdf = Path.Combine(dir, $"{MapFile.ToLowerInvariant()}.odf");
                                    if (File.Exists(MapOdf))
                                    {
                                        // SBP Experimental
                                        if (bool.Parse(GetIniValue(MapOdf, @"SBPMapSettings", "AutoAllyTeams") ?? "false"))
                                        {
                                            MapFlags.Add("sbp_auto_ally_teams");
                                            if (bool.Parse(GetIniValue(MapOdf, @"SBPMapSettings", "WingmanGame") ?? "false"))
                                            {
                                                MapFlags.Add("sbp_wingman_game");
                                                BZCP_auto_typeOverride = "W";
                                            }
                                        }
                                        if (bool.Parse(GetIniValue(MapOdf, @"ScrapImpactZone", "SIZ_EnableScrapImpactZone") ?? "false"))
                                            MapFlags.Add("sbp_scrap_impact_zone");

                                        // SBP
                                        if (bool.Parse(GetIniValue(MapOdf, @"MPTeamGame", "isTeamGame") ?? "false"))
                                        {
                                            MapFlags.Add("sbp_auto_ally_teams");
                                            if (bool.Parse(GetIniValue(MapOdf, @"MPTeamGame", "deleteRecyclers") ?? "false"))
                                            {
                                                MapFlags.Add("sbp_wingman_game");
                                                BZCP_auto_typeOverride = "W";
                                            }
                                        }
                                    }

                                    {
                                        string MapLua2 = $"{MapFile.ToLowerInvariant()}MAP.lua";
                                        if (File.Exists(Path.Combine(dir, MapLua2)))
                                        {
                                            MapFlags.Add("sbp_map_lua");
                                        }
                                    }
                                }
                            }

                            string MapOverrideKey = $"{ModID}:{MapFile.ToLowerInvariant()}";
                            if (MapOverride.ContainsKey(MapOverrideKey))
                            {
                                customGameType = MapOverride[MapOverrideKey]?["customGameType"]?.Value<string>() ?? customGameType;
                                customGameTypeName = MapOverride[MapOverrideKey]?["customGameTypeName"]?.Value<string>() ?? customGameTypeName;
                                BZCP_ignore = MapOverride[MapOverrideKey]?["ignore"]?.Value<bool>() ?? BZCP_ignore;
                                BZCP_auto_typeFix = MapOverride[MapOverrideKey]?["typeFix"]?.Value<string>() ?? BZCP_typeFix;
                                BZCP_auto_typeOverride = MapOverride[MapOverrideKey]?["typeOverride"]?.Value<string>() ?? BZCP_typeOverride;
                                BZCP_image_richpresence = MapOverride[MapOverrideKey]?["image_richpresence"]?.Value<string>();
                            }

                            MapNames.Add(missionName);

                            if (!string.IsNullOrWhiteSpace(ModManager_NameOverride))
                                SpecialModName = ModManager_NameOverride;

                            string mapImageFolder = Path.Combine("out", "bz98r", "mods", ModID);
                            //string oldMapImageFilename = Path.Combine(mapImageFolder, MapFile.ToLowerInvariant() + ".png"); // depricate
                            string mapImageFilename = Path.Combine(mapImageFolder, $"map_{MapFile.ToLowerInvariant()}.png");
                            string hashedMapImageFileLookup = $"{ModID}\\{MapFile.ToLowerInvariant()}.bmp";
                            string hashedMapImageFile = LookupAssetCachePath(AssetCache, hashedMapImageFileLookup);
                            string OutFile = hashedMapImageFile != null ? Path.Combine("out", "bz98r", "assets", hashedMapImageFile) : null;
                            //if (File.Exists(oldMapImageFilename))
                            //    File.Move(oldMapImageFilename, mapImageFilename);

                            /*if (largeMapPreview != null && IsUrl.IsMatch(largeMapPreview))
                            {
                                if (!Directory.Exists(mapImageFolder))
                                    Directory.CreateDirectory(mapImageFolder);
                                if (!File.Exists(mapImageFilename))
                                {
                                    try
                                    {
                                        using (Image mapPreview = Image.FromFile(largeMapPreview))
                                        using (Bitmap mapPreview2 = new Bitmap(mapPreview))
                                        using (var quantized = quantizer.QuantizeImage(mapPreview2))
                                        {
                                            quantized.Save(mapImageFilename, System.Drawing.Imaging.ImageFormat.Png);
                                        }
                                        //mapPreview.Save(mapImageFilename);
                                    }
                                    catch { }
                                }
                                KnownFiles.Remove(mapImageFilename);
                            }
                            else
                            */{
                                if (!Directory.Exists(mapImageFolder))
                                    Directory.CreateDirectory(mapImageFolder);
                                string AssetImage = GetFileBZ98R(new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList(), largeMapPreview ?? $"{MapFile}.bmp", out _, out _);
                                if(AssetImage == null)
                                    AssetImage = GetFileBZ98R(new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList(), Path.ChangeExtension(largeMapPreview, ".png") ?? $"{MapFile}.png", out _, out _);
                                if (AssetImage == null)
                                    AssetImage = GetFileBZ98R(new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList(), Path.ChangeExtension(largeMapPreview, ".bmp") ?? $"{MapFile}.bmp", out _, out _);
                                if (AssetImage == null)
                                    AssetImage = GetFileBZ98R(new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList(), $"{MapFile}.bmp", out _, out _);
                                if (AssetImage != null)
                                {
                                    if ((!File.Exists(OutFile) || hashedMapImageFile == null || RehashEstablishedImagesBZ98R) && File.Exists(AssetImage))
                                    {
                                        using (MemoryStream output = new MemoryStream())
                                        {
                                            try
                                            {
                                                using (Image mapPreview = Image.FromFile(AssetImage))
                                                using (Bitmap mapPreview2 = new Bitmap(mapPreview))
                                                using (var quantized = quantizer.QuantizeImage(mapPreview2))
                                                {
                                                    output.Position = 0;
                                                    quantized.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                                                }
                                            }
                                            catch (System.ArgumentException)
                                            {
                                                try
                                                {
                                                    using (Image mapPreview = Image.FromFile(AssetImage))
                                                    using (Bitmap mapPreview2 = new Bitmap(mapPreview))
                                                    {
                                                        output.Position = 0;
                                                        mapPreview2.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                                                    }
                                                }
                                                catch
                                                {
                                                }
                                            }
                                            catch
                                            {
                                            }

                                            if(output.Position > 0)
                                            {
                                                output.Position = 0;
                                                string Hash = GetFileHash(output);
                                                output.Position = 0;
                                                string HashedPath = Path.Combine("out", "bz98r", "assets", $"{Hash}.png");
                                                AddAssetCachePath(AssetCache, hashedMapImageFileLookup, $"{Hash}.png");
                                                if (!File.Exists(HashedPath))
                                                    using (FileStream fs = File.OpenWrite(HashedPath))
                                                        output.CopyTo(fs);
                                                //SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));
                                                KnownFiles.Remove(HashedPath);
                                            }
                                        }
                                    }
                                    else if (OutFile != null)
                                    {
                                        KnownFiles.Remove(OutFile);
                                    }
                                    // kill this code later
                                    if (!File.Exists(mapImageFilename) || (File.Exists(AssetImage) && new FileInfo(AssetImage).LastWriteTimeUtc != new FileInfo(mapImageFilename).LastWriteTimeUtc))
                                    {
                                        try
                                        {
                                            using (Image mapPreview = Image.FromFile(AssetImage))
                                            using (Bitmap mapPreview2 = new Bitmap(mapPreview))
                                            using (var quantized = quantizer.QuantizeImage(mapPreview2))
                                            {
                                                quantized.Save(mapImageFilename, System.Drawing.Imaging.ImageFormat.Png);
                                            }

                                            new FileInfo(mapImageFilename).LastWriteTimeUtc = new FileInfo(AssetImage).LastWriteTimeUtc;
                                        }
                                        catch (System.ArgumentException)
                                        {
                                            try
                                            {
                                                using (Image mapPreview = Image.FromFile(AssetImage))
                                                using (Bitmap mapPreview2 = new Bitmap(mapPreview))
                                                {
                                                    mapPreview2.Save(mapImageFilename, System.Drawing.Imaging.ImageFormat.Png);
                                                }

                                                new FileInfo(mapImageFilename).LastWriteTimeUtc = new FileInfo(AssetImage).LastWriteTimeUtc;
                                            }
                                            catch
                                            {
                                            }
                                        }
                                        catch
                                        {
                                        }
                                    }
                                }
                                KnownFiles.Remove(mapImageFilename);
                            }

                            {
                                var modPaths = new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList();
                                foreach (string lang in BZ98R_Langs)
                                {
                                    string descriptionFilepath = GetFileBZ98R(modPaths, $"{MapFile.ToLowerInvariant()}.des", out bool used_lang, out string mod_id_d, lang);
                                    if (descriptionFilepath != null)
                                    {
                                        string hashedDesFileLookup = used_lang ? $"{mod_id_d}\\{lang}\\{MapFile.ToLowerInvariant()}.des" : $"{mod_id_d}\\{MapFile.ToLowerInvariant()}.des";
                                        byte[] rawDES = File.ReadAllBytes(descriptionFilepath);
                                        string DES = lang == "ru" ? wind1251.GetString(rawDES).Trim() : wind1252.GetString(rawDES).Trim();

                                        // clean up bullshit
                                        // consider removing all links, but we only saw one so far, can't have our site linking other sites, it could cause SEO issues
                                        //DES = string.Join("\r\n", DES
                                        //    .Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)
                                        //    .Select(dr => dr.TrimEnd())
                                        //    .Where(dr => !dr.Contains(@"discord.gg/battlezonestrategy")));
                                        DES = string.Join("\r\n", DES
                                            .Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)
                                            .Select(dr => dr.TrimEnd())
                                            .Where(dr => !DiscordInvite.IsMatch(dr)));

                                        string vHash = GetStringHash(DES);
                                        string vHashedPath = Path.Combine("out", "bz98r", "assets", $"{vHash}.des");
                                        AddAssetCachePath(AssetCache, hashedDesFileLookup, $"{vHash}.des");
                                        if (!File.Exists(vHashedPath))
                                            File.WriteAllText(vHashedPath, DES);
                                        //SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));
                                        KnownFiles.Remove(vHashedPath);
                                    }
                                }
                            }

                            MicroVehicle[] vehicles = null;
                            {
                                var modPaths = new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList();
                                string filepath = GetFileBZ98R(modPaths, $"{MapFile.ToLowerInvariant()}.vxt", out _, out string mod_id_v, null);
                                if (filepath != null)
                                {
                                    string hashedNetVehFileLookup = $"{mod_id_v}\\{MapFile.ToLowerInvariant()}.vxt";
//Console.WriteLine($"\tLoading Vehicles: {filepath}");
                                    vehicles = GetVehicleList(filepath, Factions, mod_id_v);
                                    string JSON = JsonConvert.SerializeObject(vehicles, Formatting.None);
                                    string Hash = GetStringHash(JSON);
                                    string HashedPath = Path.Combine("out", "bz98r", "assets", $"{Hash}.json");
                                    AddAssetCachePath(AssetCache, hashedNetVehFileLookup, $"{Hash}.json");
                                    if (!File.Exists(HashedPath))
                                        File.WriteAllText(HashedPath, JSON);
                                    //SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));
                                    KnownFiles.Remove(HashedPath);
                                    bool AllPilotOrNoWeapons = true;
                                    foreach (MicroVehicle v in vehicles)
                                    {
                                        //Console.WriteLine($"\t\t{v.odf}");
                                        if (AllPilotOrNoWeapons)
                                        {
                                            string odfFilepath = GetFileBZ98R(modPaths, $"{v.odf}.odf", out _, out string mod_id_v2, null);
                                            if (odfFilepath != null)
                                            {
                                                string classLabel = GetIniValue(odfFilepath, "GameObjectClass", "classLabel");
                                                if (string.IsNullOrWhiteSpace(classLabel))
                                                    Console.WriteLine("unknown classLabel");
                                                switch (classLabel)
                                                {
                                                    case "person":
                                                        break;
                                                    default:
                                                        for (int i = 1; i < 6; i++)
                                                        {
                                                            string weaponOdf = GetIniValue(odfFilepath, "GameObjectClass", $"weaponName{i}");
                                                            if (!string.IsNullOrWhiteSpace(weaponOdf))
                                                                AllPilotOrNoWeapons = false;
                                                        }
                                                        break;
                                                }
                                            }
                                            else
                                            {

                                            }
                                        }

                                        if (!VehicleValueByMap.ContainsKey(MapFile.ToLowerInvariant()))
                                            VehicleValueByMap[MapFile.ToLowerInvariant()] = new Dictionary<string, MicroVehicle>();
                                        VehicleValueByMap[MapFile.ToLowerInvariant()][v.odf] = v;

                                        if (!VehicleValueCountName.ContainsKey(v.odf))
                                            VehicleValueCountName[v.odf] = new Dictionary<string, int>();
                                        if (!VehicleValueCountName[v.odf].ContainsKey(v.name))
                                            VehicleValueCountName[v.odf][v.name] = 0;
                                        VehicleValueCountName[v.odf][v.name]++;

                                        if (!VehicleValueCountDes.ContainsKey(v.odf))
                                            VehicleValueCountDes[v.odf] = new Dictionary<string, int>();
                                        if (!VehicleValueCountDes[v.odf].ContainsKey(v.des))
                                            VehicleValueCountDes[v.odf][v.des] = 0;
                                        VehicleValueCountDes[v.odf][v.des]++;

                                        foreach (string lang in BZ98R_Langs)
                                        {
                                            string descriptionFilepath = GetFileBZ98R(modPaths, v.des, out bool used_lang, out string mod_id_d, lang);
                                            if (descriptionFilepath != null)
                                            {
                                                string hashedDesFileLookup = used_lang ? $"{mod_id_d}\\{lang}\\{v.des}" : $"{mod_id_d}\\{v.des}";
                                                byte[] rawDES = File.ReadAllBytes(descriptionFilepath);
                                                string DES = lang == "ru" ? wind1251.GetString(rawDES).Trim() : wind1252.GetString(rawDES).Trim();
                                                string vHash = GetStringHash(DES);
                                                string vHashedPath = Path.Combine("out", "bz98r", "assets", $"{vHash}.des");
                                                AddAssetCachePath(AssetCache, hashedDesFileLookup, $"{vHash}.des");
                                                if (!File.Exists(vHashedPath))
                                                    File.WriteAllText(vHashedPath, DES);
                                                //SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));
                                                KnownFiles.Remove(vHashedPath);

                                                //if (!used_lang || lang == "en")
                                                //{
                                                //    if (!VehicleValueCountDes.ContainsKey(v.odf))
                                                //        VehicleValueCountDes[v.odf] = new Dictionary<string, int>();
                                                //    if (!VehicleValueCountDes[v.odf].ContainsKey(vHash))
                                                //        VehicleValueCountDes[v.odf][vHash] = 0;
                                                //    VehicleValueCountDes[v.odf][vHash]++;
                                                //}
                                            }
                                        }
                                    }

                                    if (AllPilotOrNoWeapons && (gameType == "D" || gameType == "A"))
                                    {
                                        MapFlags.Add("pilot_dm");
                                        BZCP_auto_typeOverride = "P";
                                    }
                                }
                            }




                            if (!MapDataGlobal.ContainsKey(ModID))
                                MapDataGlobal[ModID] = new Dictionary<string, MapData>();

                            if (MapDataGlobal[ModID].ContainsKey(MapFile.ToLowerInvariant()))
                            {
                                var mapData = MapDataGlobal[ModID][MapFile.ToLowerInvariant()];
                                mapData.Min = int.Parse(minPlayers);
                                mapData.Max = int.Parse(maxPlayers);
                                mapData.Type = gameType;
                                mapData.CustomType = customGameType;
                                mapData.CustomTypeName = customGameTypeName;
                                mapData.Title = missionName;
                                mapData.ParentType = mapType;
                                mapData.Flags = MapFlags.Count > 0 ? MapFlags.OrderBy(dr => dr).ToArray() : null;
                                if (vehicles != null)
                                    mapData.Vehicles = new HashSet<string>(vehicles.Select(dr => dr.odf));
                                mapData.MissionDll = missionDll;
                                mapData.BZCP_Ignore = BZCP_ignore;
                                mapData.BZCP_Filters = BZCP_filter?.ToArray();
                                mapData.BZCP_TypeFix = BZCP_typeFix;
                                mapData.BZCP_TypeOverride = BZCP_typeOverride;
                                mapData.BZCP_Auto_TypeFix = BZCP_auto_typeFix;
                                mapData.BZCP_Auto_TypeOverride = BZCP_auto_typeOverride;
                                mapData.BZCP_image_richpresence = BZCP_image_richpresence;
                            }
                            else
                            {
                                MapDataGlobal[ModID][MapFile.ToLowerInvariant()] = new MapData(
                                    Min: int.Parse(minPlayers),
                                    Max: int.Parse(maxPlayers),
                                    Type: gameType,
                                    CustomType: customGameType,
                                    CustomTypeName: customGameTypeName,
                                    Title: missionName,
                                    //Vehicles: new HashSet<string>(),
                                    Vehicles: vehicles != null ? new HashSet<string>(vehicles.Select(dr => dr.odf)) : null,
                                    ParentType: mapType,
                                    Flags: MapFlags.Count > 0 ? MapFlags.OrderBy(dr => dr).ToArray() : null,
                                    
                                    missionDll,
                                    BZCP_ignore,
                                    BZCP_filter?.ToArray(),
                                    BZCP_typeFix,
                                    BZCP_typeOverride,
                                    BZCP_auto_typeFix,
                                    BZCP_auto_typeOverride,
                                    BZCP_image_richpresence);
                            }

                            {
                                string HeightMapFile = GetFileBZ98R(new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList(), $"{MapFile}.hg2", out _, out _);
                                if(HeightMapFile != null)
                                {
                                    if (MapDataGlobal[ModID][MapFile.ToLowerInvariant()].pHash == null // pHash is unknown
                                        || ForceRegenerateBZ98RPHash
                                        //|| !File.Exists(MapDataFile) // destination file doesn't exist (should happen when pHash is unknown though
                                        || (new FileInfo(HeightMapFile).LastWriteTimeUtc > new FileInfo(MapDataFile).LastWriteTimeUtc.AddDays(-1))) // HG2 is newwer than data export file
                                    {
                                        try
                                        {
                                            MapDataGlobal[ModID][MapFile.ToLowerInvariant()].pHash = GeneratePerceptualHashFromHG2(HeightMapFile);
                                        }
                                        catch { }
                                    }
                                }
                            }

                            //Dictionary<string, Vehicle> Vehicles = GetUnitList(new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList(), $"{MapFile}.vxt");

                            //if (Vehicles.Count > 0)
                            //{
                            //    if (!VehiclesGlobal.ContainsKey(ModID))
                            //        VehiclesGlobal[ModID] = new Dictionary<string, Vehicle>();
                            //    foreach (var x in Vehicles)
                            //    {
                            //        //Console.WriteLine($"{x.Key}\t{x.Value.Name}\t{string.Join(";", x.Value.Description.Select(dx => dx.Key + ":" + dx.Value.Replace("\r\n", "\\r\\n")))}");
                            //        if (!VehiclesGlobal[ModID].ContainsKey($"{x.Value.ModID}:{x.Key}")) VehiclesGlobal[ModID][$"{x.Value.ModID}:{x.Key}"] = new Vehicle(x.Value.Name, x.Value.ModID, new Dictionary<string, FileAndContents>());
                            //        foreach (var y in x.Value.Description)
                            //        {
                            //            if (!VehiclesGlobal[ModID][$"{x.Value.ModID}:{x.Key}"].Description.ContainsKey(y.Key))
                            //                VehiclesGlobal[ModID][$"{x.Value.ModID}:{x.Key}"].Description[y.Key] = y.Value;
                            //        }
                            //        MapDataGlobal[ModID][MapFile.ToLowerInvariant()].Vehicles.Add($"{x.Value.ModID}:{x.Key}");
                            //    }
                            //}
                        }
                    }

                    if (LuaFiles.Count > 0)
                    {
                        Console.WriteLine($"BZ98R\t{ModID}\tLUA SCAN");
                        // very stupid "parser", but it's good enough for this
                        List<string> OldLines = new List<string>();
                        bool AddedMoreLua = true;
                        string RequireFixIsBroken = null;
                        if (File.Exists(Path.Combine(dir, "RequireFix.lua")))
                        {
                            Console.WriteLine($"BZ98R\t{ModID}\tLUA SCAN\tRequireFix.lua");
                            string luaText = File.ReadAllText(Path.Combine(dir, "RequireFix.lua"));
                            string[] luaLines = luaText.Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
                            Regex InitalizeFunction = new Regex(@"function\s+Initialize\s*\(\s*(?<var>[a-zA-Z][a-zA-Z0-9]*)\s*\)");
                            bool inFunction = false;
                            string paramaterName = null;
                            foreach (string line in luaLines)
                            {
                                if (inFunction)
                                {
                                    if (line.Trim() == "end")
                                        break;
                                    Regex lineOfMaximumStupid = new Regex($@"{Regex.Escape(paramaterName)}\s*=\s*(?<string>(""[^""]+""|'[^']+'))");
                                    var initMatch = lineOfMaximumStupid.Match(line);
                                    if (initMatch.Success)
                                    {
                                        RequireFixIsBroken = initMatch.Groups["string"].Value.Trim('"', '\'');
                                        break;
                                    }
                                }
                                else
                                {
                                    var initMatch = InitalizeFunction.Match(line);
                                    if (initMatch.Success)
                                    {
                                        inFunction = true;
                                        paramaterName = initMatch.Groups["var"].Value;
                                    }
                                }
                            }
                        }
                        while (AddedMoreLua)
                        {
                            AddedMoreLua = false;
                            foreach (string LuaFile in LuaFiles.ToList())
                            {
                            Console.WriteLine($"BZ98R\t{ModID}\tLUA SCAN\t{LuaFile}");
                                string luaText = File.ReadAllText(Path.Combine(dir, LuaFile));
                                string[] luaLines = luaText.Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
                                string RequireVar = null;
                                foreach (string line in luaLines)
                                {
                                    if (luaRequireDetector.IsMatch(line))
                                    {
                                        string requiredScript = luaRequireDetector.Match(line).Groups["string"].Value;
                                        if (!string.IsNullOrWhiteSpace(requiredScript))
                                        {
                                            requiredScript = requiredScript.Trim('"', '\'');
                                            if (requiredScript == @"RequireFix")
                                            {
                                                RequireVar = luaRequireDetector.Match(line).Groups["var"].Value;
                                            }
                                            else
                                            {
                                                string requiredLua = $"{requiredScript.ToLowerInvariant()}.lua";
                                                if (File.Exists(Path.Combine(dir, requiredLua)))
                                                    AddedMoreLua = AddedMoreLua || LuaFiles.Add(requiredLua);
                                            }
                                        }
                                    }
                                    else if (RequireVar != null)
                                    {
                                        Regex Initalize = new Regex($@"{Regex.Escape(RequireVar)}\s*\.\s*Initialize\s*\(\s*((?<var>[a-zA-Z][a-zA-Z0-9]*)|(?<string>(""[^""]+""|'[^']+')))\s*\)");
                                        var initMatch = Initalize.Match(line);
                                        if (initMatch.Success)
                                        {
                                            string variable = initMatch.Groups["var"].Value;
                                            string stringName = initMatch.Groups["string"].Value;
                                            if (!string.IsNullOrWhiteSpace(variable))
                                            {
                                                string Composite = string.Empty;
                                                for (int i = OldLines.Count - 1; i >= 0; i--)
                                                {
                                                    string oldLine = OldLines[i];
                                                    if (oldLine.Contains(variable))
                                                    {
                                                        for (int j = i; j < OldLines.Count; j++)
                                                        {
                                                            Composite += " ";
                                                            Composite += OldLines[j];
                                                        }

                                                        // evaluate super-construct to see if it contains what we're after
                                                        var m = Regex.Match(Composite, $@"\s*{variable}\s*=\s*((?<arr>\{{[^{{]*}})|(?<string>(""[^""]+""|'[^']+')))");
                                                        if (m.Success)
                                                        {
                                                            if (RequireFixIsBroken != null)
                                                            {
                                                                Dependencies.Add(RequireFixIsBroken);
                                                            }
                                                            else
                                                            {
                                                                string arr = m.Groups["arr"].Value;
                                                                stringName = m.Groups["string"].Value;
                                                                if (!string.IsNullOrWhiteSpace(arr))
                                                                {
                                                                    arr = arr.Trim('{', '}');
                                                                    string[] arrParts = arr.Split(',');
                                                                    foreach (string arrPart in arrParts)
                                                                    {
                                                                        string arrPartTrim = arrPart.Trim();
                                                                        if (!string.IsNullOrWhiteSpace(arrPartTrim))
                                                                        {
                                                                            arrPartTrim = arrPartTrim.Trim('"', '\'');
                                                                            Dependencies.Add(arrPartTrim);
                                                                        }
                                                                    }
                                                                }
                                                                else if (!string.IsNullOrWhiteSpace(stringName))
                                                                {
                                                                    stringName = stringName.Trim('"', '\'');
                                                                    Dependencies.Add(stringName);
                                                                }
                                                            }
                                                            break;
                                                        }
                                                    }
                                                }
                                            }
                                            else if (!string.IsNullOrWhiteSpace(stringName))
                                            {
                                                if (RequireFixIsBroken != null)
                                                {
                                                    Dependencies.Add(RequireFixIsBroken);
                                                }
                                                else
                                                {
                                                    stringName = stringName.Trim('"', '\'');
                                                    Dependencies.Add(stringName);
                                                }
                                            }
                                        }
                                    }

                                    OldLines.Add(line);
                                }
                            }
                        }
                    }
                    Dependencies.Remove(ModID); // remove self if in list

//Console.WriteLine("\tVehicleWork");
                    //if (MapNames.Count > 0) // found any maps
                    {
                        // attempt hotfix for map data getting way out of date
                        if (MapDataGlobal.ContainsKey(ModID))
                        {
                            foreach (var map in MapDataGlobal[ModID])
                            {
//Console.WriteLine($"\t{map.Key}");
                                if (map.Value.Vehicles != null)
                                {
                                    HashSet<string> idAppliedVehicles = new HashSet<string>();
                                    foreach (var v in map.Value.Vehicles)
                                    {
//Console.WriteLine($"\t\t{v}");
                                        string odf = v.Split(':').Last();
                                        var paths = new (string, string)[] { (dir, ModID) }.Concat(BZ98R_Paths).ToList();
                                        GetFileBZ98R(paths, $"{odf}.odf", out _, out string ModIdUsed);
                                        // it's possible that a map is loaded from the old JSON that doesn't exist anymore
                                        // when this happens, the vehicle ODF can be invalid
                                        // because of this we're going to make those maps consider their units unique
                                        if (!VehicleValueCountDes.ContainsKey(odf) || !VehicleValueCountName.ContainsKey(odf) || VehicleValueCountDes[odf].Count > 1 || VehicleValueCountName[odf].Count > 1)
                                        {
                                            // map specific because there's more than one variation
                                            string id = $"{(ModIdUsed ?? ModID)}:{map.Key}:{odf}";
                                            idAppliedVehicles.Add(id);
                                        }
                                        else
                                        {
                                            // not map specific
                                            string id = $"{(ModIdUsed ?? ModID)}:{odf}";
                                            idAppliedVehicles.Add(id);
                                        }
                                    }
                                    map.Value.Vehicles = idAppliedVehicles;
                                }
                            }

                            string mapDataPath = Path.Combine("out", "bz98r", "mods", ModID, "maps.json");
                            string MapsJsonData = null;
                            if (File.Exists(mapDataPath))
                                MapsJsonData = File.ReadAllText(mapDataPath);
                            string MapsJsonDataNew = JsonConvert.SerializeObject(MapDataGlobal[ModID]);
                            if (MapsJsonDataNew != MapsJsonData)
                            {
                                File.WriteAllText(Path.Combine("out", "bz98r", "mods", ModID, $"maps.json"), MapsJsonDataNew);
                                KnownFiles.Remove(Path.Combine("out", "bz98r", "mods", ModID, $"maps.json"));
                            }
                        }

                        string modDataPath = Path.Combine("out", "bz98r", "mods", ModID, "mod.json");
                        string modImagePathPng = Path.Combine("out", "bz98r", "mods", ModID, "mod.png");
                        string modImagePathGif = Path.Combine("out", "bz98r", "mods", ModID, "mod.gif");
                        string modImagePathWebp = Path.Combine("out", "bz98r", "mods", ModID, "mod.webp");
                        string modImagePathTmp = Path.Combine("out", "bz98r", "mods", ModID, "mod.tmp");
                        string JsonData = null;
                        if (File.Exists(modDataPath))
                            JsonData = File.ReadAllText(modDataPath);
                        ModDescription desc = null;
                        if (JsonData != null)
                        {
                            try
                            {
                                desc = JsonConvert.DeserializeObject<ModDescription>(JsonData);
                            }
                            catch { }
                        }
                        if (desc == null)
                            desc = new ModDescription();
                        try
                        {
                            if (!desc.WorkshopRemoved && WorkshopCheckEnabled && (string.IsNullOrWhiteSpace(desc.WorkshopName) || (!File.Exists(modImagePathPng) && !File.Exists(modImagePathGif) && !File.Exists(modImagePathWebp))))
                            {
                                Console.WriteLine($"BZ98R\t{ModID}\tWorkshopCheck");
                                string WorkshopName;
                                string WorkshopImage;
                                bool workshopSuccess = GetSteamWorkshopData(UInt64.Parse(ModID).ToString(), out WorkshopName, out WorkshopImage); // let the exception catch if it can't
                                desc.WorkshopName = WorkshopName ?? desc.WorkshopName;
                                desc.WorkshopRemoved = !workshopSuccess;
                                if (WorkshopImage != null)// && !File.Exists(modImagePathPng) && !File.Exists(modImagePathGif))
                                {
                                    try
                                    {
                                        if (!Directory.Exists(Path.GetDirectoryName(modImagePathTmp)))
                                            Directory.CreateDirectory(Path.GetDirectoryName(modImagePathTmp));
                                        if (File.Exists(modImagePathTmp))
                                            File.Delete(modImagePathTmp);
                                        using (var http = new WebClient())
                                        {
                                            http.DownloadFile(WorkshopImage.Split('?')[0], modImagePathTmp);
                                            byte[] sig = new byte[16];
                                            using (var fs = File.OpenRead(modImagePathTmp))
                                                fs.Read(sig, 0, 16);
                                            if (sig[0] == 0x47 && sig[1] == 0x49 && sig[2] == 0x46)
                                            {
                                                File.Move(modImagePathTmp, modImagePathGif);
                                            }
                                            else if (sig[ 0] == 0x52 && sig[ 1] == 0x49 && sig[ 2] == 0x46 && sig[ 3] == 0x46
                                                  && sig[ 8] == 0x57 && sig[ 9] == 0x45 && sig[10] == 0x42 && sig[11] == 0x50
                                                  && sig[12] == 0x56 && sig[13] == 0x50 && sig[14] == 0x38 && sig[15] == 0x58)
                                            {
                                                File.Move(modImagePathTmp, modImagePathWebp);
                                            }
                                            else
                                            {
                                                using (Bitmap rawModImage = Bitmap.FromFile(modImagePathTmp) as Bitmap)
                                                using (Bitmap modImage = new Bitmap(rawModImage.Width, rawModImage.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                                                //using (Bitmap modImage = new Bitmap(rawModImage.Width, rawModImage.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                                                {
                                                    using (Graphics gr = Graphics.FromImage(modImage))
                                                    {
                                                        gr.DrawImage(rawModImage, new Rectangle(0, 0, rawModImage.Width, rawModImage.Height));
                                                    }

                                                    try
                                                    {
                                                        using (var quantized = quantizer.QuantizeImage(modImage))
                                                        {
                                                            quantized.Save(modImagePathPng, System.Drawing.Imaging.ImageFormat.Png);
                                                        }
                                                    }
                                                    catch (System.ArgumentException)
                                                    {
                                                        modImage.Save(modImagePathPng, System.Drawing.Imaging.ImageFormat.Png);
                                                    }
                                                }
                                            }
                                        }
                                        if (File.Exists(modImagePathTmp))
                                            File.Delete(modImagePathTmp);
                                    }
                                    catch
                                    {
                                    }
                                }
                                Thread.Sleep(1000);
                            }
                        }
                        catch { }
                        // BZ98R dependencies are unordered for now, technicly they are ordered but... their code is a mess as people who hate me wrote this system and they're retarded
                        desc.Dependencies = Dependencies.Count > 0 ? Dependencies.ToList() : null;
                        desc.Types = ModTypes.Count > 0 ? ModTypes.ToList() : null;
                        //if (desc.IonDriverTags == null)
                        //    desc.IonDriverTags = new HashSet<string>();
                        desc.IonDriverTags = new HashSet<string>(); // let's try always rebuilding this
                        if (whitelist.HasValue)
                        {
                            if (whitelist.Value)
                                desc.IonDriverTags.Add("mp_addon");
                            else
                                desc.IonDriverTags.Add("sp_addon");
                        }
                        if (desc.Types?.Contains("campaign") ?? false)
                            desc.IonDriverTags.Add("campaign");
                        if (desc.Types?.Contains("instant_action") ?? false)
                            desc.IonDriverTags.Add("instant_action");
                        if (desc.Types?.Contains("multiplayer") ?? false)
                            desc.IonDriverTags.Add("multiplayer");
                        
                        if (hasMusicOverride) desc.IonDriverTags.Add("music");
                        if (hasSfxOverride) desc.IonDriverTags.Add("sfx");
                        if (hasTextureOverride) desc.IonDriverTags.Add("texture");
                        if (hasShell) desc.IonDriverTags.Add("shell");
                        if (hasReticle) desc.IonDriverTags.Add("reticle");

                        if (string.IsNullOrWhiteSpace(desc.WorkshopName))
                            desc.WorkshopName = null;
                        if (!string.IsNullOrWhiteSpace(SpecialModName))
                        {
                            desc.Name = SpecialModName;
                        }
                        else if (!string.IsNullOrWhiteSpace(SpecialModName2) && ModTypes.Count == 1 && MapNames.Count <= 1)
                        {
                            desc.Name = SpecialModName2;
                        }
                        else
                        {
                            if (MapNames.Count == 1)
                            {
                                desc.Name = MapNames.First();
                            }
                            else
                            {
                                desc.Name = null;
                            }
                        }

                        string NewJsonData = JsonConvert.SerializeObject(desc);
                        if (NewJsonData != JsonData)
                        {
                            string SavePath = Path.GetDirectoryName(modDataPath);
                            if (!Directory.Exists(SavePath))
                                Directory.CreateDirectory(SavePath);
                            File.WriteAllText(modDataPath, NewJsonData);
                        }
                        KnownFiles.Remove(modDataPath);
                        KnownFiles.Remove(modImagePathPng);
                        KnownFiles.Remove(modImagePathGif);
                        KnownFiles.Remove(modImagePathWebp);
                    }
                }

                // TODO: move this out of global logic, though it still needs logic for mod 0
                //foreach (var kv in VehiclesGlobal.ToList())
                //{
                //    if (kv.Key == "0")
                //        continue;
                //
                //    foreach (var kv2 in kv.Value.ToList())
                //    {
                //        if(VehiclesGlobal["0"].ContainsKey(kv2.Key))
                //        {
                //            if(VehiclesGlobal["0"][kv2.Key].Name == kv2.Value.Name)
                //            {
                //                int CountKnownDescriptions = 0;
                //                foreach (var kv3 in VehiclesGlobal["0"][kv2.Key].Description.ToList())
                //                {
                //                    if (VehiclesGlobal["0"][kv2.Key].Description.ContainsKey(kv3.Key))
                //                    {
                //                        if (VehiclesGlobal["0"][kv2.Key].Description[kv3.Key] == kv3.Value)
                //                        {
                //                            //VehiclesGlobal[kv.Key][kv2.Key].Description.Remove(kv3.Key);
                //                            CountKnownDescriptions++;
                //                        }
                //                    }
                //                }
                //                if(CountKnownDescriptions == VehiclesGlobal["0"][kv2.Key].Description.Count)
                //                {
                //                    VehiclesGlobal[kv.Key].Remove(kv2.Key);
                //                }
                //            }
                //        }
                //    }
                //
                //    if (VehiclesGlobal[kv.Key].Count == 0)
                //        VehiclesGlobal.Remove(kv.Key);
                //}

                // TODO: move this out of global logic, though it still needs logic for mod 0
                if (!Directory.Exists(Path.Combine("out", "bz98r")))
                    Directory.CreateDirectory(Path.Combine("out", "bz98r"));
                //File.WriteAllText(Path.Combine("out", "bz98r", "mods", "netveh.json"), JsonConvert.SerializeObject(DefaultMapVehicles.Select(dr => $"0:{dr}")));
                KnownFiles.Remove(Path.Combine("out", "bz98r", "mods", "netveh.json"));
                //foreach (var kv in VehiclesGlobal)
                //{
                //    if (!Directory.Exists(Path.Combine("out", "bz98r", "mods", kv.Key)))
                //        Directory.CreateDirectory(Path.Combine("out", "bz98r", "mods", kv.Key));
                //    File.WriteAllText(Path.Combine("out", "bz98r", "mods", kv.Key, "vehicles.json"), JsonConvert.SerializeObject(kv.Value));
                //    KnownFiles.Remove(Path.Combine("out", "bz98r", "mods", kv.Key, "vehicles.json"));
                //}

                // TODO: move this out of global logic, though it still needs logic for mod 0, already have this saving for every mod but 0 but need to confirm it's correct
                foreach (var kv in MapDataGlobal)
                {
                    if (!Directory.Exists(Path.Combine("out", "bz98r", "mods", kv.Key)))
                        Directory.CreateDirectory(Path.Combine("out", "bz98r", "mods", kv.Key));
                    File.WriteAllText(Path.Combine("out", "bz98r", "mods", kv.Key, $"maps.json"), JsonConvert.SerializeObject(kv.Value));
                    KnownFiles.Remove(Path.Combine("out", "bz98r", "mods", kv.Key, $"maps.json"));
                }

                {
                    StringBuilder BZCP_Maplist = new StringBuilder();
                    BZCP_Maplist.AppendLine(@"# maps mislabeled as KOTH, relabel as STRAT");
                    BZCP_Maplist.AppendLine(@"# also handle any other remaps");
                    Queue<string> DelayedLines = new Queue<string>();
                    foreach (var ModMaps in MapDataGlobal)
                    {
                        string[] CurrentTypes = ModMaps.Value.Select(dr => dr.Value.Type).Distinct().ToArray();
                        string[] RemapTypes = ModMaps.Value.Select(dr => dr.Value.BZCP_Auto_TypeFix).Where(dr => dr != null).Distinct().ToArray();

                        foreach(string CurrentType in CurrentTypes)
                        {
                            foreach(string RemapType in RemapTypes)
                            {
                                var MapsUnderConsideration = ModMaps.Value.ToList().Where(dr => dr.Value.Type == CurrentType && !dr.Value.BZCP_Ignore);
                                bool AnyMapsInTypeDontRemap = MapsUnderConsideration.Any(dr => !(dr.Value.Flags?.Contains("bad_type") ?? false) || dr.Value.BZCP_Auto_TypeFix == null);
                                var MapsThatDontMapTheSameButDoRemap = MapsUnderConsideration.Where(dr => !(dr.Value.Flags?.Contains("bad_type") ?? false) || dr.Value.BZCP_Auto_TypeFix != RemapType);
                                if (AnyMapsInTypeDontRemap || MapsThatDontMapTheSameButDoRemap.Count() > 1)
                                {
                                    // individiual maps
                                    foreach (var Map in MapsUnderConsideration)
                                    {
                                        // note that if the map has a non-automatic typefix, we won't list it since we're lisiting individual maps
                                        if ((Map.Value.Flags?.Contains("bad_type") ?? false) && Map.Value.BZCP_Auto_TypeFix == RemapType && Map.Value.BZCP_TypeFix == null)
                                        {
                                            DelayedLines.Enqueue($"F{RemapType}\t{ModMaps.Key}\t{Map.Key}\t{CurrentType}");
                                        }
                                    }
                                }
                                else
                                {
                                    // all maps of type in mod
                                    BZCP_Maplist.AppendLine($"F{RemapType}\t{ModMaps.Key}\t*\t{CurrentType}");

                                    // hot-patch the few maps that don't match exactly as expected
                                    foreach (var Map in MapsThatDontMapTheSameButDoRemap)
                                    {
                                        // note that if the map has a non-automatic typefix, we won't list it since its own ini will do the work in game
                                        if ((Map.Value.Flags?.Contains("bad_type") ?? false) && Map.Value.BZCP_Auto_TypeFix == RemapType && Map.Value.BZCP_TypeFix == null)
                                        {
                                            DelayedLines.Enqueue($"F{RemapType}\t{ModMaps.Key}\t{Map.Key}\t{CurrentType}");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    while (DelayedLines.Count > 0)
                        BZCP_Maplist.AppendLine(DelayedLines.Dequeue());
                    BZCP_Maplist.AppendLine();


                    BZCP_Maplist.AppendLine(@"# remove maps that literally crash when selected");
                    foreach (var ModMaps in MapDataGlobal)
                        foreach (var Map in ModMaps.Value)
                            if (Map.Value.BZCP_Ignore)
                                BZCP_Maplist.AppendLine($"K\t{ModMaps.Key}\t{Map.Key}");
                    BZCP_Maplist.AppendLine();


                    BZCP_Maplist.AppendLine(@"# map display type override");
                    foreach (var ModMaps in MapDataGlobal)
                    {
                        string[] CurrentTypes = ModMaps.Value.Select(dr => dr.Value.Type).Distinct().ToArray();
                        string[] RemapTypes = ModMaps.Value.Select(dr => dr.Value.BZCP_Auto_TypeOverride).Where(dr => dr != null).Distinct().ToArray();

                        foreach (string CurrentType in CurrentTypes)
                        {
                            foreach (string RemapType in RemapTypes)
                            {
                                var MapsUnderConsideration = ModMaps.Value.ToList().Where(dr => dr.Value.Type == CurrentType && !dr.Value.BZCP_Ignore);
                                bool AnyMapsInTypeDontRemap = MapsUnderConsideration.Any(dr => dr.Value.BZCP_Auto_TypeOverride == null);
                                var MapsThatDontMapTheSameButDoRemap = MapsUnderConsideration.Where(dr => dr.Value.BZCP_Auto_TypeOverride != RemapType);
                                if (AnyMapsInTypeDontRemap || MapsThatDontMapTheSameButDoRemap.Count() > 1)
                                {
                                    // individiual maps
                                    foreach (var Map in MapsUnderConsideration)
                                    {
                                        // note that if the map has a non-automatic typefix, we won't list it since we're lisiting individual maps
                                        if (Map.Value.BZCP_Auto_TypeOverride == RemapType && Map.Value.BZCP_TypeOverride == null)
                                        {
                                            DelayedLines.Enqueue($"O{RemapType}\t{ModMaps.Key}\t{Map.Key}\t{CurrentType}");
                                        }
                                    }
                                }
                                else
                                {
                                    // all maps of type in mod
                                    BZCP_Maplist.AppendLine($"O{RemapType}\t{ModMaps.Key}\t*\t{CurrentType}");

                                    // hot-patch the few maps that don't match exactly as expected
                                    foreach (var Map in MapsThatDontMapTheSameButDoRemap)
                                    {
                                        // note that if the map has a non-automatic typefix, we won't list it since its own ini will do the work in game
                                        if (Map.Value.BZCP_Auto_TypeOverride == RemapType && Map.Value.BZCP_TypeOverride == null)
                                        {
                                            DelayedLines.Enqueue($"O{RemapType}\t{ModMaps.Key}\t{Map.Key}\t{CurrentType}");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    while (DelayedLines.Count > 0)
                        BZCP_Maplist.AppendLine(DelayedLines.Dequeue());
                    BZCP_Maplist.AppendLine();

                    BZCP_Maplist.AppendLine("# special maps");
                    BZCP_Maplist.AppendLine("S");
                    foreach (var ModMaps in MapDataGlobal)
                        foreach (var Map in ModMaps.Value)
                            if (Map.Value.BZCP_Auto_TypeOverride == "C")
                                BZCP_Maplist.AppendLine($"X\t{ModMaps.Key}\t{Map.Key}");
                    BZCP_Maplist.AppendLine();

                    BZCP_Maplist.AppendLine("#MG\tEnglish\tFrench\tGerman\tSpanish\tItalian\tRussian\tPortuguese\t# Custom Gamemode Example");
                    BZCP_Maplist.AppendLine();

                    BZCP_Maplist.AppendLine("# \"Testing\" map filter");
                    BZCP_Maplist.AppendLine("M\tTesting\tTesting\tTesting\tTesting\tTesting\tTesting\tTesting");
                    BZCP_Maplist.AppendLine("X\ttest\t*"); // any map in a mod with id "test" will be in testing filter
                    BZCP_Maplist.AppendLine();

                    foreach (string filter in new string[] {
                        "M\tBattlegrounds\tBattlegrounds\tBattlegrounds\tBattlegrounds\tBattlegrounds\tBattlegrounds\tBattlegrounds",
                        "M\tSBP\tSBP\tSBP\tSBP\tSBP\tSBP\tSBP",
                        "G\tWingman Strategy\tWingman Strategy\tWingman Strategy\tWingman Strategy\tWingman Strategy\tWingman Strategy\tWingman Strategy",
                        "#G\tSample\tFrench\tGerman\tSpanish\tItalian\tRussian\tPortuguese\t# Custom Gamemode Example",
                    })
                    {
                        string filterEnglish = filter.Split('\t')[1];
                        BZCP_Maplist.AppendLine($"# \"{filterEnglish}\" map filter");
                        BZCP_Maplist.AppendLine(filter);
                        HashSet<string> ExistingLines = new HashSet<string>();
                        Console.WriteLine($"BZ98R\tFILTER\t{filterEnglish}");
                        foreach (var ModMaps in MapDataGlobal)
                        {
                            if (FilterBakes.ContainsKey(ModMaps.Key) && FilterBakes[ModMaps.Key].ToObject<string[]>().Contains(filterEnglish))
                            {
                                if (ExistingLines.Add($"X\t{ModMaps.Key}\t*"))
                                {
                                    Console.WriteLine($"BZ98R\tFILTER\t{filterEnglish}\t{ModMaps.Key}\t*");
                                    BZCP_Maplist.AppendLine($"X\t{ModMaps.Key}\t*");
                                }
                            }
                            foreach (var Map in ModMaps.Value)
                            {
                                if (!Map.Value.BZCP_Ignore)
                                {
                                    if (FilterBakes.ContainsKey($"{ModMaps.Key}:{Map.Key}") && FilterBakes[$"{ModMaps.Key}:{Map.Key}"].ToObject<string[]>().Contains(filterEnglish))
                                    {
                                        if (ExistingLines.Add($"X\t{ModMaps.Key}\t{Map.Key}"))
                                        {
                                            Console.WriteLine($"BZ98R\tFILTER\t{filterEnglish}\t{ModMaps.Key}\t{Map.Key}");
                                            BZCP_Maplist.AppendLine($"X\t{ModMaps.Key}\t{Map.Key}");
                                        }
                                    }
                                }
                            }
                        }
                        switch (filterEnglish)
                        {
                            case "SBP":
                                foreach (var ModMaps in MapDataGlobal)
                                {
                                    var ModMapsFiltered = ModMaps.Value.Where(Map => !Map.Value.BZCP_Ignore);
                                    if (ModMapsFiltered.Any(Map => !(Map.Value.Flags?.Contains("sbp") ?? false)))
                                    {
                                        foreach (var Map in ModMapsFiltered)
                                            if (Map.Value.Flags?.Contains("sbp") ?? false)
                                                if (ExistingLines.Add($"X\t{ModMaps.Key}\t{Map.Key}"))
                                                {
                                                    Console.WriteLine($"BZ98R\tFILTER\t{filterEnglish}\t{ModMaps.Key}\t{Map.Key}");
                                                    BZCP_Maplist.AppendLine($"X\t{ModMaps.Key}\t{Map.Key}");
                                                }
                                    }
                                    else
                                    {
                                        if (ExistingLines.Add($"X\t{ModMaps.Key}\t*"))
                                        {
                                            Console.WriteLine($"BZ98R\tFILTER\t{filterEnglish}\t{ModMaps.Key}\t*");
                                            BZCP_Maplist.AppendLine($"X\t{ModMaps.Key}\t*");
                                        }
                                    }
                                }
                                break;
                            case "Wingman Strategy":
                                foreach (var ModMaps in MapDataGlobal)
                                {
                                    var ModMapsFiltered = ModMaps.Value.Where(Map => !Map.Value.BZCP_Ignore);
                                    if (ModMapsFiltered.Any(Map => !(Map.Value.Flags?.Contains("sbp_wingman_game") ?? false)))
                                    {
                                        foreach (var Map in ModMapsFiltered)
                                            if (Map.Value.Flags?.Contains("sbp_wingman_game") ?? false)
                                                if (ExistingLines.Add($"X\t{ModMaps.Key}\t{Map.Key}"))
                                                {
                                                    Console.WriteLine($"BZ98R\tFILTER\t{filterEnglish}\t{ModMaps.Key}\t{Map.Key}");
                                                    BZCP_Maplist.AppendLine($"X\t{ModMaps.Key}\t{Map.Key}");
                                                }
                                    }
                                    else
                                    {
                                        if (ExistingLines.Add($"X\t{ModMaps.Key}\t*"))
                                        {
                                            Console.WriteLine($"BZ98R\tFILTER\t{filterEnglish}\t{ModMaps.Key}\t*");
                                            BZCP_Maplist.AppendLine($"X\t{ModMaps.Key}\t*");
                                        }
                                    }
                                }
                                break;
                        }
                        BZCP_Maplist.AppendLine();
                    }

                    File.WriteAllText(BZ98R_BZCP_Maplist, BZCP_Maplist.ToString());
                }

                /*foreach (var kv in MapDataGlobal)
                {
                    foreach (var kv2 in kv.Value)
                    {
                        string ItemMapKey = kv2.Key;
                        MapData ItemMapData = kv2.Value;
                    }
                    //string NewImage = GetFileBZ98R(BZ98R_Paths, $"{prop.Name}.hg2", out _, out _);
                }*/

                //string raw = JsonConvert.SerializeObject(new { MapDataGlobal, VehiclesGlobal });

                SaveAssetCache(AssetCache, Path.Combine("out", "bz98r", "assets.json"));

                // faction data
                {
                    string factionOutFile = Path.Combine("out", "bz98r", "factions.json");
                    string JsonData = File.Exists(factionOutFile) ? File.ReadAllText(factionOutFile) : string.Empty;
                    string NewJsonData = Factions["data"].ToString();
                    
                    if (JsonData != NewJsonData)
                    {
                        File.WriteAllText(factionOutFile, NewJsonData);
                    }

                    KnownFiles.Remove(factionOutFile);
                }

                foreach (string file in Directory.EnumerateFiles(Path.Combine("out", "bz98r", "resources")))
                    KnownFiles.Remove(file);

                foreach (string KnownFile in KnownFiles)
                {
                    if (!KnownFile.EndsWith(@"\vehicles.json")) // temporarily preserve old files
                        File.Delete(KnownFile);
                }
                //string WD = Directory.GetCurrentDirectory();
            }

            if (DoBZCC)
            {
                if (!Directory.Exists(Path.Combine("out", "bzcc", "mods")))
                    Directory.CreateDirectory(Path.Combine("out", "bzcc", "mods"));

                if (!File.Exists(Path.Combine("out", "bzcc", "assets.json")))
                    File.WriteAllText(Path.Combine("out", "bzcc", "assets.json"), @"{}");
                JObject AssetCache = JObject.Parse(File.ReadAllText(Path.Combine("out", "bzcc", "assets.json")));

                //HashSet<string> KnownFiles = Directory.EnumerateFiles(Path.Combine("out", "bzcc"), "*", SearchOption.AllDirectories).Select(dr => dr.Substring(WD.Length)).ToHashSet();
                HashSet<string> KnownFiles = Directory.EnumerateFiles(Path.Combine("out", "bzcc"), "*", SearchOption.AllDirectories).ToHashSet();
                
                KnownFiles.Remove(Path.Combine("out", "bzcc", "getdata.php"));
                KnownFiles.Remove(Path.Combine("out", "bzcc", "nomap.png"));
                KnownFiles.Remove(Path.Combine("out", "bzcc", "audit.json"));
                KnownFiles.Remove(Path.Combine("out", "bzcc", "assets.json"));
                KnownFiles.Remove(Path.Combine("out", "bzcc", "mods", "0", "mod.json"));

                Dictionary<string, JObject> MapConfigMemo = new Dictionary<string, JObject>();
                HashSet<string> MapAssetsMemo = new HashSet<string>();

                BZCC_Workshop = ConfigurationManager.AppSettings[$"BZCC_Workshop"];
                BZCC_InstallPath = ConfigurationManager.AppSettings[$"BZCC_InstallPath"];

                Dictionary<string, string> Configs = new Dictionary<string, string>();
                Configs.Add("0", Path.Combine(BZCC_InstallPath, "bzone.cfg"));

                Dictionary<string, List<string>> assetDependencies = new Dictionary<string, List<string>>();

                foreach (string path in Directory.EnumerateDirectories(BZCC_Workshop))
                {
                    string ModID = Path.GetFileName(path);
                    string iniPath = Path.Combine(path, ModID + ".ini");
                    string desPath = Path.Combine(path, ModID + ".des");
                    if (!File.Exists(iniPath))
                        iniPath = Path.Combine(path, "mod.ini"); // deal with mods that are made badly
                    if (!File.Exists(iniPath))
                        continue;
                    string modName = GetIniValue(iniPath, "WORKSHOP", "modName");
                    string modType = GetIniValue(iniPath, "WORKSHOP", "modType")?.ToLowerInvariant();
                    string modDesc = null;
                    if (File.Exists(desPath))
                    {
                        modDesc = File.ReadAllText(desPath);
                        if (string.IsNullOrWhiteSpace(modDesc))
                            modDesc = null;
                    }
                    if (modType == "config")
                    {
                        Configs.Add(ModID, Path.Combine(path, ModID + ".cfg"));
                    }
                    string[] assetDependencies_ = GetIniValue(iniPath, "WORKSHOP", "assetDependencies")?.Split(',');
                    assetDependencies[ModID] = assetDependencies_?.Where(dr => dr != null)?.Select(dr => dr.Trim()).Where(dr => dr.Length > 0).ToList();

                    HashSet<string> IonDriverTags = new HashSet<string>();
                    if (modType == "addon")
                    {
                        string musicPath = Path.Combine(path, "addonAssets", "music");
                        if (Directory.Exists(musicPath))
                        {
                            for (int i = 2; i < 20; i++)
                            {
                                string candidateFile = Path.Combine(musicPath, $"cdaudiotrack{i}.ogg");
                                if (File.Exists(candidateFile))
                                {
                                    IonDriverTags.Add("music");
                                    break;
                                }
                                candidateFile = Path.Combine(musicPath, $"cdaudiotrack{i:D2}.ogg");
                                if (File.Exists(candidateFile))
                                {
                                    IonDriverTags.Add("music");
                                    break;
                                }
                            }
                        }

                        string addonAssetsPath = Path.Combine(path, "addonAssets");
                        if (Directory.EnumerateFiles(addonAssetsPath, "*.wav", SearchOption.AllDirectories).Any())
                            IonDriverTags.Add("sfx");
                        //if (Directory.EnumerateFiles(addonAssetsPath, "*.dds", SearchOption.AllDirectories).Any())
                        //    IonDriverTags.Add("texture");
                        bool HasShell = false;
                        bool HasReticle = false;
                        bool HasTexture = false;
                        foreach (string ddsFilePath in Directory.EnumerateFiles(addonAssetsPath, "*.dds", SearchOption.AllDirectories).Concat(Directory.EnumerateFiles(addonAssetsPath, "*.tga", SearchOption.AllDirectories)))
                        {
                            string ddsFileName = Path.GetFileNameWithoutExtension(ddsFilePath).ToLowerInvariant();
                            switch (ddsFileName)
                            {
                                case "colorize":
                                case "colorize_x1_5":
                                case "colorize_x2_0":
                                case "colorize_x2_5":
                                case "colorize_x3_0":
                                case "colorize_x3_5":
                                case "colorize_x4_0":
                                case "colorize_x4_5":
                                case "colorize_x5_0":
                                    HasShell = true;
                                    break;
                                case "ir_cann":
                                case "ir_com":
                                case "ir_horn":
                                case "ir_mag":
                                case "ir_mort":
                                case "ir_rckt":
                                case "ir_shad":
                                case "sr_cann":
                                case "sr_mort":
                                case "sr_rcksp":
                                    HasReticle = true;
                                    break;
                                default:
                                    if (ddsFileName.StartsWith("iv")
                                     || ddsFileName.StartsWith("ib")
                                     || ddsFileName.StartsWith("fv")
                                     || ddsFileName.StartsWith("fb")
                                     || ddsFileName.StartsWith("ap")
                                        )
                                        HasTexture = true;
                                    break;
                            }
                            if (HasShell && HasTexture)
                                break; // we can't find anything else so stop
                        }
                        if (!HasShell)
                            HasShell = Directory.EnumerateFiles(addonAssetsPath, "*.cfg", SearchOption.AllDirectories).Any();
                        if (HasShell)
                            IonDriverTags.Add("shell");
                        if (HasReticle)
                            IonDriverTags.Add("reticle");
                        if (HasTexture)
                            IonDriverTags.Add("texture");
                    }

                    string modDataPath = Path.Combine("out", "bzcc", "mods", ModID, "mod.json");
                    string modImagePathPng = Path.Combine("out", "bzcc", "mods", ModID, "mod.png");
                    string modImagePathGif = Path.Combine("out", "bzcc", "mods", ModID, "mod.gif");
                    string modImagePathWebp = Path.Combine("out", "bzcc", "mods", ModID, "mod.webp");
                    string modImagePathTmp = Path.Combine("out", "bzcc", "mods", ModID, "mod.tmp");
                    ModDescription newModDesc = new ModDescription() {
                        Name = modName,
                        Type = modType,
                        Description = modDesc,
                        Dependencies = assetDependencies[ModID],
                        IonDriverTags = IonDriverTags,
                    };
                    ModDescription oldModDesc = null;
                    string JsonData = null;
                    if (File.Exists(modDataPath))
                        JsonData = File.ReadAllText(modDataPath);
                    if (!string.IsNullOrEmpty(JsonData))
                        try
                        {
                            oldModDesc = JsonConvert.DeserializeObject<ModDescription>(JsonData);
                        }
                        catch { }
                    if (oldModDesc != null)
                    {
                        if (oldModDesc.WorkshopName != null)
                            newModDesc.WorkshopName = oldModDesc.WorkshopName;
                        //newModDesc.SearchOrder = oldModDesc.SearchOrder;
                        newModDesc.SearchPaths = oldModDesc.SearchPaths;
                        newModDesc.WorkshopRemoved = oldModDesc.WorkshopRemoved;
                    }
                    try
                    {
                        if (!newModDesc.WorkshopRemoved && WorkshopCheckEnabled && (string.IsNullOrWhiteSpace(newModDesc.WorkshopName) || (!File.Exists(modImagePathPng) && !File.Exists(modImagePathGif) && !File.Exists(modImagePathWebp))))
                        {
                            Console.WriteLine($"BZCC\t{ModID}\tWorkshopCheck");
                            string WorkshopName;
                            string WorkshopImage;
                            bool workshopSuccess = GetSteamWorkshopData(UInt64.Parse(ModID).ToString(), out WorkshopName, out WorkshopImage); // let the exception catch if it can't
                            newModDesc.WorkshopName = WorkshopName ?? newModDesc.WorkshopName;
                            newModDesc.WorkshopRemoved = !workshopSuccess;
                            if (WorkshopImage != null && !File.Exists(modImagePathPng) && !File.Exists(modImagePathGif))
                            {
                                try
                                {
                                    if (!Directory.Exists(Path.GetDirectoryName(modImagePathTmp)))
                                        Directory.CreateDirectory(Path.GetDirectoryName(modImagePathTmp));
                                    if (File.Exists(modImagePathTmp))
                                        File.Delete(modImagePathTmp);
                                    using (var http = new WebClient())
                                    {
                                        http.DownloadFile(WorkshopImage.Split('?')[0], modImagePathTmp);
                                        byte[] sig = new byte[16];
                                        using (var fs = File.OpenRead(modImagePathTmp))
                                            fs.Read(sig, 0, 16);
                                        if (sig[0] == 0x47 && sig[1] == 0x49 && sig[2] == 0x46)
                                        {
                                            File.Move(modImagePathTmp, modImagePathGif);
                                        }
                                        else if(sig[ 0] == 0x52 && sig[ 1] == 0x49 && sig[ 2] == 0x46 && sig[ 3] == 0x46
                                             && sig[ 8] == 0x57 && sig[ 9] == 0x45 && sig[10] == 0x42 && sig[11] == 0x50
                                             && sig[12] == 0x56 && sig[13] == 0x50 && sig[14] == 0x38 && sig[15] == 0x58)
                                        {
                                            File.Move(modImagePathTmp, modImagePathWebp);
                                        }
                                        else if (sig[0] == (byte)'D' && sig[1] == (byte)'D' && sig[2] == (byte)'S' && sig[3] == (byte)' ')
                                        {
                                            // might be that insane person who uploaded a DDS to steam workshop as the image

                                            Pfim.IImage _image = Pfim.Pfim.FromFile(modImagePathTmp);
                                            if (_image.Compressed)
                                                _image.Decompress();

                                            if (_image.Format == Pfim.ImageFormat.Rgba32)
                                            {
                                                using (SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Bgra32> image = SixLabors.ImageSharp.Image.LoadPixelData<SixLabors.ImageSharp.PixelFormats.Bgra32>(_image.Data, _image.Width, _image.Height))
                                                using (Bitmap mapPreview2 = image.ToBitmap())
                                                using (var quantized = quantizer.QuantizeImage(mapPreview2))
                                                {
                                                    quantized.Save(modImagePathPng, System.Drawing.Imaging.ImageFormat.Png);
                                                }
                                            }
                                            else if (_image.Format == Pfim.ImageFormat.Rgb24)
                                            {
                                                using (SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Bgr24> image = SixLabors.ImageSharp.Image.LoadPixelData<SixLabors.ImageSharp.PixelFormats.Bgr24>(_image.Data, _image.Width, _image.Height))
                                                using (Bitmap mapPreview2 = image.ToBitmap())
                                                {
                                                    using (Bitmap mapPreview3 = new Bitmap(mapPreview2.Width, mapPreview2.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                                                    {
                                                        using (Graphics gr = Graphics.FromImage(mapPreview3))
                                                        {
                                                            gr.DrawImage(mapPreview2, new Rectangle(0, 0, mapPreview2.Width, mapPreview2.Height));
                                                        }

                                                        using (var quantized = quantizer.QuantizeImage(mapPreview3))
                                                        {
                                                            quantized.Save(modImagePathPng, System.Drawing.Imaging.ImageFormat.Png);
                                                        }
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                throw new Exception("Unsupported pixel format (" + _image.Format + ")");
                                            }
                                        }
                                        else
                                        {
                                            using (Bitmap rawModImage = Bitmap.FromFile(modImagePathTmp) as Bitmap)
                                            using (Bitmap modImage = new Bitmap(rawModImage.Width, rawModImage.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                                            //using (Bitmap modImage = new Bitmap(rawModImage.Width, rawModImage.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                                            {
                                                using (Graphics gr = Graphics.FromImage(modImage))
                                                {
                                                    gr.DrawImage(rawModImage, new Rectangle(0, 0, rawModImage.Width, rawModImage.Height));
                                                }

                                                using (var quantized = quantizer.QuantizeImage(modImage))
                                                {
                                                    quantized.Save(modImagePathPng, System.Drawing.Imaging.ImageFormat.Png);
                                                }
                                            }
                                        }
                                    }
                                    if (File.Exists(modImagePathTmp))
                                        File.Delete(modImagePathTmp);
                                }
                                catch
                                {
                                }

                                File.Delete(modImagePathPng + ".tmp");
                            }
                            Thread.Sleep(1000);
                        }
                    }
                    catch { }
                    string NewJsonData = JsonConvert.SerializeObject(newModDesc);
                    if (NewJsonData != JsonData)
                    {
                        string SavePath = Path.GetDirectoryName(modDataPath);
                        if (!Directory.Exists(SavePath))
                            Directory.CreateDirectory(SavePath);
                        File.WriteAllText(modDataPath, NewJsonData);
                    }
                    KnownFiles.Remove(modDataPath);
                    KnownFiles.Remove(modImagePathPng);
                    KnownFiles.Remove(modImagePathGif);
                    KnownFiles.Remove(modImagePathWebp);
                }

                foreach (var kb in Configs)
                {
                    Console.WriteLine($"BZCC\t{kb.Key}");

                    string doc = File.ReadAllText(kb.Value);
                    CFG_File file = CFGGeneralParser.CFG_File.Parse(doc);

                    Dictionary<string, List<(string Command, string Param)>> Streams = new Dictionary<string, List<(string Command, string Param)>>();
                    List<string> ActiveStreams = new List<string>();
                    List<(string Path, bool Recursive, string ModOwnerMap, string ModOwnerAsset)> Dirs = new List<(string Path, bool Recursive, string ModOwnerMap, string ModOwnerAsset)>();

                    file.items.ToList<CFG_Item>().ForEach(item =>
                    {
                        if (item.GetType() != typeof(CFG_Comment))
                        {
                            CFG_Node node = (CFG_Node)item;

                            switch (node.Name)
                            {
                                case "ConfigureFileSystem":
                                    ((CFG_FullNode)node).Children.ToList<CFG_Item>().ForEach(subItem =>
                                    {
                                        if (subItem.GetType() != typeof(CFG_Comment))
                                        {
                                            CFG_Node subNode = (CFG_Node)subItem;

                                            switch (subNode.Name)
                                            {
                                                case "ConfigureStream":
                                                    {
                                                        string StreamKey = ((CFG_StringParameter)subNode.Parameters.First()).Value;
                                                        Streams[StreamKey] = new List<(string Command, string Param)>();

                                                        ((CFG_FullNode)subNode).Children.ToList<CFG_Item>().ForEach(subItem2 =>
                                                        {
                                                            if (subItem2.GetType() != typeof(CFG_Comment))
                                                            {
                                                                CFG_Node subNode2 = (CFG_Node)subItem2;

                                                                switch (subNode2.Name)
                                                                {
                                                                    case "AddDirRecurse":
                                                                    case "AddDir":
                                                                    case "AddLocalWorkshopDirRecurse":
                                                                    case "AddLangDir":
                                                                        {
                                                                            string Paramater = ((CFG_StringParameter)subNode2.Parameters.First()).Value;
                                                                            Streams[StreamKey].Add((subNode2.Name, Paramater));
                                                                        }
                                                                        break;
                                                                    case "EnableAddonMods":
                                                                    case "AddWorkshopConfigs":
                                                                    case "AddGlobalConfigMod":
                                                                        Streams[StreamKey].Add((subNode2.Name, null));
                                                                        break;
                                                                }
                                                            }
                                                        });
                                                    }
                                                    break;
                                                case "SetActiveStream":
                                                    {
                                                        string StreamKey = ((CFG_StringParameter)subNode.Parameters.First()).Value;
                                                        ActiveStreams.Add(StreamKey);
                                                    }
                                                    break;
                                            }
                                        }
                                    });
                                    break;
                            }
                        }
                    });

                    foreach(string key in ActiveStreams)
                    {
                        if(Streams.ContainsKey(key))
                        {
                            foreach(var pair in Streams[key])
                            {
                                string path = pair.Param
                                    ?.Replace("@rootdir", BZCC_InstallPath)
                                    ?.Replace("@workshop", BZCC_Workshop)
                                    ?.Replace("@mydocsdir", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Battlezone Combat Commander"));
                                switch (pair.Command)
                                {
                                    case "AddDirRecurse":
                                        if (pair.Param == @"@rootdir\maps")
                                        {
                                            Dirs.Add((path, true, "0", "0")); // default maps are special
                                        }
                                        else if(pair.Param.Contains("@workshop"))
                                        {
                                            if (Directory.Exists(path))
                                            {
                                                string modId = pair.Param.Substring(pair.Param.IndexOf("@workshop") + "@workshop".Length).Split(new char[] { '\\', '/' }, 2, StringSplitOptions.RemoveEmptyEntries)[0];
                                                Dirs.Add((path, true, modId, modId));
                                            }
                                        }
                                        else
                                        {
                                            if (Directory.Exists(path))
                                                Dirs.Add((path, true, null, (pair.Param.Contains("@rootdir") ? "0" : null)));
                                        }
                                        break;
                                    case "AddDir":
                                        if (Directory.Exists(path))
                                            Dirs.Add((path, false, null, (pair.Param.Contains("@rootdir") ? "0" : null)));
                                        break;
                                    case "AddLocalWorkshopDirRecurse":
                                        {
                                            string newPath = Path.Combine(Path.GetDirectoryName(kb.Value), path);
                                            if (Directory.Exists(newPath))
                                                Dirs.Add((newPath, true, kb.Key, kb.Key));
                                        }
                                        break;
                                    //case "AddDir": Dirs.Add((Path.Combine(path,"bz2r_?LANG?"), true)); break;
                                    case "AddLangDir":
                                        {
                                            string newPath = Path.Combine(path, "bz2r_en");
                                            if (Directory.Exists(newPath))
                                                Dirs.Add((newPath, true,
                                                    (pair.Param.Contains("@workshop") ? pair.Param.Split(new char[] { '\\' })[1] : null),
                                                    (pair.Param.Contains("@rootdir") ? "0" : (pair.Param.Contains("@workshop") ? pair.Param.Split(new char[] { '\\' })[1] : null))));
                                        }
                                        break;
                                    //case "EnableAddonMods": break; // ignore this, it is addon insertion
                                    //case "AddWorkshopConfigs": foreach (string workshopPath in Directory.EnumerateDirectories(BZCC_Workshop, "*", SearchOption.TopDirectoryOnly)) { Dirs.Add((workshopPath, false, null)); } break; // loads to level of every mod, just loading the mod's info file
                                    case "AddGlobalConfigMod":
                                        if (assetDependencies.ContainsKey(kb.Key))
                                        {
                                            assetDependencies[kb.Key]?.ForEach(dr => {
                                                string newPath = Path.Combine(BZCC_Workshop, dr);
                                                if (Directory.Exists(newPath))
                                                    Dirs.Add((newPath, true, dr, dr));
                                            });
                                        }
                                        break;
                                }
                            }
                        }
                    }

                    // TODO consider case insensitive replacement
                    List <(string dir, string remote, bool recursive, string ModOwnerMap, string ModOwnerAsset)> CleanedDirs = Dirs.Select(dr => (
                        dr.Path,
                        CleanPathForOutput(dr.Path),
                        dr.Recursive, dr.ModOwnerMap, dr.ModOwnerAsset)
                    ).Where(dr => dr.Item2 != @"@mydocsdir\addon").ToList();

                    // active map source list for this mod
                    //List<string> ModDirs = Dirs.Where(dr => dr.ModOwnerMap != null).Select(dr => dr.ModOwnerMap)/*.NonConsecutive()*/.ToList();

                    // active asset source list for this asset
                    //List<string> AssetDirs = Dirs.Where(dr => dr.ModOwnerAsset != null).Select(dr => dr.ModOwnerAsset).NonConsecutive().ToList();

                    /*if (kb.Key != "0")
                    {
                        OutputData[kb.Key].DependenciesMap = ModDirs;
                        OutputData[kb.Key].DependenciesAssets = AssetDirs;
                    }*/

                    // map infs and the mod they came from
                    //HashSet<(string map, string path, string mod)> MapList = GetBZCCMapList(Dirs);
                    HashSet<(string map, string path, string outPath, string mod)> MapList = GetBZCCMapListMP(CleanedDirs);
                    // TODO consider baking this data in the future
                    HashSet<(string map, string path, string outPath, string mod)> MapListIA = GetBZCCMapListIA(CleanedDirs);

                    // if the file is not in mod "0", it was modifieds
                    string ModIdMissionListFound = @"0";
                    string missionsOdfFile = GetBZCCFilePath(CleanedDirs, @"missions.odf", out ModIdMissionListFound);

                    // no need to do this unless we want to note config maps that have music
                    /*for (int i = 2; i < 20; i++)
                    {
                        string ModIdMusicFound = @"0";
                        GetBZCCMusicTrack(CleanedDirs, i, out ModIdMusicFound);
                    }*/

                    //if (kb.Key != "0")
                    {
                        string modDataPath = Path.Combine("out", "bzcc", "mods", kb.Key, "mod.json");
                        string JsonData = File.ReadAllText(modDataPath);
                        ModDescription newModDesc = JsonConvert.DeserializeObject<ModDescription>(JsonData);
                        //newModDesc.SearchOrder = AssetDirs;
                        newModDesc.SearchPaths = CleanedDirs.Select(dr => new SearchPath() { Path = dr.remote, Recursive = dr.recursive }).ToList();
                        newModDesc.Maps = MapList.Select(dr => $"{dr.mod}:{dr.map}").ToList();
                        if (newModDesc.IonDriverTags == null)
                            newModDesc.IonDriverTags = new HashSet<string>();
                        if (kb.Key == "0" || MapList.Any(dr => dr.mod != "0"))
                            newModDesc.IonDriverTags.Add("multiplayer");
                        if (kb.Key == "0" || MapListIA.Any(dr => dr.mod != "0"))
                            newModDesc.IonDriverTags.Add("instant_action");
                        if (kb.Key == "0" || ModIdMissionListFound != "0")
                        {
                            // TODO more complex checking of the missions.odf file
                            newModDesc.IonDriverTags.Add("campaign");
                        }

                        string NewJsonData = JsonConvert.SerializeObject(newModDesc);
                        if (NewJsonData != JsonData)
                        {
                            string SavePath = Path.GetDirectoryName(modDataPath);
                            if (!Directory.Exists(SavePath))
                                Directory.CreateDirectory(SavePath);
                            File.WriteAllText(modDataPath, NewJsonData);
                        }
                    }

                    foreach (var map in MapList)
                    {
                        string MapID = $"{map.mod}:{map.map}";
                        Console.Write($"BZCC\t{kb.Key}");
                        if (!MapConfigMemo.ContainsKey(MapID))
                        {
                            Console.WriteLine($"\t{MapID}");

                            //string OutFile = Path.Combine("out", "bzcc", map.mod, $"map_{map.map}.json");
                            //KnownFiles.Remove(Path.GetFullPath(Path.Combine("out", "bzcc", "mods", map.mod, $"map_{map.map}.json"))); // temporary

                            string mapDescPath = map.outPath.ToLowerInvariant();
                            //string LookupPath = mapDescPath;
                            string LookupPath = Path.ChangeExtension(mapDescPath, ".json");
                            string HashBasedFile = LookupAssetCachePath(AssetCache, LookupPath);
                            string OutFile = HashBasedFile != null ? Path.Combine("out", "bzcc", "assets", HashBasedFile) : null;
                            if (ForceRegenerateBZCCMapJson || HashBasedFile == null || (new FileInfo(map.path).LastWriteTimeUtc > new FileInfo(OutFile).LastWriteTimeUtc))
                            {
                                // we will use the hash of the filename rather than the contents for the ini file
                                string Hash;
                                using (SHA256 sha256Hash = SHA256.Create())
                                    Hash = BitConverter.ToString(sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(mapDescPath))).Replace("-", string.Empty).ToLowerInvariant();
                                string HashedPath = Path.Combine("out", "bzcc", "assets", $"{Hash}.json");

                                JObject Description = new JObject();
                                JObject NetVars = new JObject();
                                bool teamplay = false;
                                bool type_dm = false;
                                bool type_strat = false;
                                bool type_all = false;
                                string custom_shell_page = null;
                                for (int i = 0; i < 128; i++)
                                {
                                    string ivar = GetIniValue(map.path, "NetVars", $"ivar{i}");
                                    string ivarMin = GetIniValue(map.path, "NetVars", $"ivar{i}Min");
                                    string ivarMax = GetIniValue(map.path, "NetVars", $"ivar{i}Max");
                                    if (ivar != null)
                                    {
                                        NetVars[$"ivar{i}"] = ivar;
                                        if (i == 3) teamplay = ivar == "1";
                                        if (i == 5) type_dm = ivar == "1";
                                        if (i == 5) type_strat = ivar == "2";
                                        if (i == 5)
                                            type_all = ivar == "0"; // should fix this when it happens somehow
                                    }
                                    if (ivarMin != null) NetVars[$"ivar{i}Min"] = ivarMin;
                                    if (ivarMax != null) NetVars[$"ivar{i}Max"] = ivarMax;
                                }
                                for (int i = 0; i < 32; i++)
                                {
                                    string svar = GetIniValue(map.path, "NetVars", $"svar{i}");
                                    if (svar != null)
                                    {
                                        NetVars[$"svar{i}"] = svar;
                                        if (i == 7) // custom shell page, we can infer stuff from this
                                            custom_shell_page = svar;
                                    }
                                }

                                string missionName = GetIniValue(map.path, "DESCRIPTION", "missionName");
                                string mapTga = GetIniValue(map.path, "DESCRIPTION", "mapTga");
                                string mapDesc = GetIniValue(map.path, "DESCRIPTION", "mapDesc");
                                string mySide = GetIniValue(map.path, "DESCRIPTION", "mySide");

                                if (string.IsNullOrWhiteSpace(missionName)
                                 && string.IsNullOrWhiteSpace(mapTga)
                                 && string.IsNullOrWhiteSpace(mapDesc)
                                 && string.IsNullOrWhiteSpace(mySide)
                                 && NetVars.Count == 0)
                                    continue;

                                if (missionName != null) Description["missionName"] = missionName;
                                if (mapTga != null) Description["mapTga"] = Path.GetFileNameWithoutExtension(mapTga).ToLowerInvariant();
                                if (mapDesc != null) Description["mapDesc"] = mapDesc.ToLowerInvariant();

                                MapConfigMemo[MapID] = new JObject();
                                MapConfigMemo[MapID]["netVars"] = NetVars;
                                MapConfigMemo[MapID]["description"] = Description;

                                if (type_strat && custom_shell_page == "stctf")
                                {
                                    JObject GameMode = new JObject();
                                    GameMode["type"] = $"{(teamplay ? "TEAM_" : string.Empty)}STCTF";
                                    GameMode["name"] = $"{(teamplay ? "Team " : string.Empty)}Strategy Capture the Flag";
                                    MapConfigMemo[MapID]["game_mode"] = GameMode;
                                }

                                //if (!Directory.Exists(Path.Combine("out", "bzcc", "mods", map.mod)))
                                //    Directory.CreateDirectory(Path.Combine("out", "bzcc", "mods", map.mod));
                                //if (!Directory.Exists(Path.GetDirectoryName(OutFile)))
                                //    Directory.CreateDirectory(Path.GetDirectoryName(OutFile));

                                AddAssetCachePath(AssetCache, LookupPath, $"{Hash}.json");
                                File.WriteAllText(HashedPath, JsonConvert.SerializeObject(MapConfigMemo[MapID]));
                                OutFile = HashedPath;
                                new FileInfo(OutFile).LastWriteTimeUtc = new FileInfo(map.path).LastWriteTimeUtc;
                                SaveAssetCache(AssetCache, Path.Combine("out", "bzcc", "assets.json"));
                                KnownFiles.Remove(OutFile);
                            }
                            else
                            {
                                MapConfigMemo[MapID] = JObject.Parse(File.ReadAllText(OutFile));
                                KnownFiles.Remove(OutFile);
                            }
                        }
                        else
                        {
                            Console.ForegroundColor = ConsoleColor.DarkGray;
                            Console.WriteLine($"\t{MapID}");
                            Console.ResetColor();
                        }
                        if (MapConfigMemo.ContainsKey(MapID))
                        {
                            string ModIdAssetFound;

                            string mapPreview = MapConfigMemo[MapID]["description"]["mapTga"]?.Value<string>()?.ToLowerInvariant();
                            if (!string.IsNullOrEmpty(mapPreview))
                            {
                                string mapPreviewPath = GetBZCCFilePath(CleanedDirs, $"{mapPreview}.dds", out ModIdAssetFound);
                                // scan for people who didn't properly format their map preview, bad people, stop doing bad things
                                if (mapPreviewPath == null)
                                    mapPreviewPath = GetBZCCFilePath(CleanedDirs, new string[] {
                                        $"{mapPreview}.bmp",
                                        $"{mapPreview}.tga",
                                        $"{mapPreview}.png",
                                        $"{mapPreview}.jpg",
                                        $"{mapPreview}.jpeg",
                                    }, out ModIdAssetFound);
                                // end scan
                                string mapPreviewID = $"{ModIdAssetFound}:{mapPreview}.dds";
                                if (!string.IsNullOrEmpty(mapPreviewPath) && !MapAssetsMemo.Contains(mapPreviewID))
                                {
                                    string LookupPath = Path.Combine(Path.GetDirectoryName(CleanPathForOutput(mapPreviewPath)), $"{mapPreview.ToLowerInvariant()}.png");
                                    string HashBasedFile = LookupAssetCachePath(AssetCache, LookupPath);
                                    string OutFile = Path.Combine("out", "bzcc", "assets", HashBasedFile ?? string.Empty);
                                    if (!File.Exists(OutFile) || HashBasedFile == null || RehashEstablishedImagesBZCC || new FileInfo(mapPreviewPath).LastWriteTimeUtc > new FileInfo(OutFile).LastWriteTimeUtc)
                                    {
                                        using (MemoryStream output = new MemoryStream())
                                        {
                                            // try as if it's a DDS first, we will for now do alternate in the catch even though that's dumb
                                            try
                                            {
                                                // vestigial but we'll keep it for now
                                                if (File.Exists("tmp.bin"))
                                                    File.Delete("tmp.bin");

                                                Pfim.IImage _image = Pfim.Pfim.FromFile(mapPreviewPath);
                                                if (_image.Compressed)
                                                    _image.Decompress();

                                                if (_image.Format == Pfim.ImageFormat.Rgba32)
                                                {
                                                    using (SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Bgra32> image = SixLabors.ImageSharp.Image.LoadPixelData<SixLabors.ImageSharp.PixelFormats.Bgra32>(_image.Data, _image.Width, _image.Height))
                                                    using (Bitmap mapPreview2 = image.ToBitmap())
                                                    using (var quantized = quantizer.QuantizeImage(mapPreview2))
                                                    {
                                                        //quantized.Save("tmp.bin", System.Drawing.Imaging.ImageFormat.Png);
                                                        output.Position = 0;
                                                        quantized.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                                                        //new FileInfo("tmp.bin").LastWriteTimeUtc = new FileInfo(mapPreviewPath).LastWriteTimeUtc;
                                                        //OutFile = "tmp.bin";
                                                    }
                                                }
                                                else if (_image.Format == Pfim.ImageFormat.Rgb24)
                                                {
                                                    using (SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Bgr24> image = SixLabors.ImageSharp.Image.LoadPixelData<SixLabors.ImageSharp.PixelFormats.Bgr24>(_image.Data, _image.Width, _image.Height))
                                                    using (Bitmap mapPreview2 = image.ToBitmap())
                                                    {
                                                        using (Bitmap mapPreview3 = new Bitmap(mapPreview2.Width, mapPreview2.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                                                        {
                                                            using (Graphics gr = Graphics.FromImage(mapPreview3))
                                                            {
                                                                gr.DrawImage(mapPreview2, new Rectangle(0, 0, mapPreview2.Width, mapPreview2.Height));
                                                            }

                                                            using (var quantized = quantizer.QuantizeImage(mapPreview3))
                                                            {
                                                                //quantized.Save("tmp.bin", System.Drawing.Imaging.ImageFormat.Png);
                                                                output.Position = 0;
                                                                quantized.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                                                                //new FileInfo("tmp.bin").LastWriteTimeUtc = new FileInfo(mapPreviewPath).LastWriteTimeUtc;
                                                                //OutFile = "tmp.bin";
                                                            }
                                                        }
                                                    }
                                                }
                                                else
                                                {
                                                    throw new Exception("Unsupported pixel format (" + _image.Format + ")");
                                                }
                                            }
                                            catch
                                            {
                                                try
                                                {
                                                    // vestigial but we'll keep it for now
                                                    if (File.Exists("tmp.bin"))
                                                        File.Delete("tmp.bin");

                                                    using (Bitmap rawMapImage = Bitmap.FromFile(mapPreviewPath) as Bitmap)
                                                    using (Bitmap mapImage = new Bitmap(rawMapImage.Width, rawMapImage.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                                                    //using (Bitmap modImage = new Bitmap(rawModImage.Width, rawModImage.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                                                    {
                                                        using (Graphics gr = Graphics.FromImage(mapImage))
                                                        {
                                                            gr.DrawImage(rawMapImage, new Rectangle(0, 0, rawMapImage.Width, rawMapImage.Height));
                                                        }

                                                        using (var quantized = quantizer.QuantizeImage(mapImage))
                                                        {
                                                            //quantized.Save("tmp.bin", System.Drawing.Imaging.ImageFormat.Png);
                                                            output.Position = 0;
                                                            quantized.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                                                            //new FileInfo("tmp.bin").LastWriteTimeUtc = new FileInfo(mapPreviewPath).LastWriteTimeUtc;
                                                            //OutFile = "tmp.bin";
                                                        }
                                                    }
                                                }
                                                catch (Exception ex)
                                                {

                                                }
                                            }

                                            if (output.Position > 0)
                                            {
                                                //string Hash = GetFileHash("tmp.bin");
                                                output.Position = 0;
                                                string Hash = GetFileHash(output);
                                                output.Position = 0;
                                                string HashedPath = Path.Combine("out", "bzcc", "assets", $"{Hash}.png");
                                                AddAssetCachePath(AssetCache, LookupPath, $"{Hash}.png");
                                                if (!File.Exists(HashedPath))
                                                    //File.Move(OutFile, HashedPath);
                                                    using (FileStream fs = File.OpenWrite(HashedPath))
                                                        output.CopyTo(fs);
                                                OutFile = HashedPath;
                                                if (new FileInfo(mapPreviewPath).LastWriteTimeUtc > new FileInfo(OutFile).LastWriteTimeUtc)
                                                    new FileInfo(OutFile).LastWriteTimeUtc = new FileInfo(mapPreviewPath).LastWriteTimeUtc;
                                                SaveAssetCache(AssetCache, Path.Combine("out", "bzcc", "assets.json"));
                                            }
                                        }
                                    }
                                    else if (OutFile != null)
                                    {
                                        KnownFiles.Remove(OutFile);
                                    }
                                    MapAssetsMemo.Add(mapPreviewID);
                                    KnownFiles.Remove(OutFile);
                                }
                            }

                            string mapDesc = MapConfigMemo[MapID]["description"]["mapDesc"]?.Value<string>()?.ToLowerInvariant();
                            if (!string.IsNullOrEmpty(mapDesc))
                            {
                                string mapDescPath = GetBZCCFilePath(CleanedDirs, mapDesc, out ModIdAssetFound);
                                string mapDescID = $"{ModIdAssetFound}:{mapDesc}";
                                if (!string.IsNullOrEmpty(mapDescPath) && !MapAssetsMemo.Contains(mapDescID))
                                {
                                    string LookupPath = Path.Combine(Path.GetDirectoryName(CleanPathForOutput(mapDescPath)), $"{Path.GetFileNameWithoutExtension(mapDesc).ToLowerInvariant()}.des");
                                    string HashBasedFile = LookupAssetCachePath(AssetCache, LookupPath);
                                    string OutFile = Path.Combine("out", "bzcc", "assets", HashBasedFile ?? string.Empty);
                                    if (ForceRegenerateBZCCDes || HashBasedFile == null || new FileInfo(mapDescPath).LastWriteTimeUtc > new FileInfo(OutFile).LastWriteTimeUtc)
                                    {
                                        //if (File.Exists("tmp.bin"))
                                        //    File.Delete("tmp.bin");
                                        //File.Copy(mapDescPath, "tmp.bin");
                                        byte[] rawDES = File.ReadAllBytes(mapDescPath);
                                        string contents = wind1252.GetString(rawDES).Trim();
                                        //File.WriteAllText("tmp.bin", wind1252.GetString(rawDES), Encoding.UTF8);

                                        //string Hash = GetFileHash(mapDescPath);
                                        string Hash = GetStringHash(contents);
                                        string HashedPath = Path.Combine("out", "bzcc", "assets", $"{Hash}.des");
                                        AddAssetCachePath(AssetCache, LookupPath, $"{Hash}.des");
                                        if (!File.Exists(HashedPath))
                                            //File.Move("tmp.bin", HashedPath);
                                            File.WriteAllText(HashedPath, contents, Encoding.UTF8);
                                        new FileInfo(HashedPath).LastWriteTimeUtc = new FileInfo(mapDescPath).LastWriteTimeUtc;
                                        OutFile = HashedPath;
                                        SaveAssetCache(AssetCache, Path.Combine("out", "bzcc", "assets.json"));
                                    }
                                    MapAssetsMemo.Add(mapDescID);
                                    KnownFiles.Remove(OutFile);
                                }
                            }
                        }
                    }
                }

                foreach (string KnownFile in KnownFiles)
                {
                    //if(File.Exists(KnownFile))
                    //File.Delete(KnownFile);
                }
            }

            if (DoUpload)
            {
                string HostName = ConfigurationManager.AppSettings[$"WinSCP_HostName"];
                string UserName = ConfigurationManager.AppSettings[$"WinSCP_UserName"];
                string Password = ConfigurationManager.AppSettings[$"WinSCP_Password"];
                string WinSCP_Remote_BZ98R = ConfigurationManager.AppSettings[$"WinSCP_Remote_BZ98R"];
                string WinSCP_Remote_BZCC = ConfigurationManager.AppSettings[$"WinSCP_Remote_BZCC"];

                try
                {
                    // Setup session options
                    SessionOptions sessionOptions = new SessionOptions
                    {
                        Protocol = Protocol.Sftp,
                        HostName = HostName,
                        UserName = UserName,
                        Password = Password,
                        //SshHostKeyFingerprint = "ssh-rsa 2048 xxxxx=",
                        GiveUpSecurityAndAcceptAnySshHostKey = true,
                    };

                    using (Session session = new Session())
                    {
                        // Will continuously report progress of synchronization
                        session.FileTransferred += FileTransferred;

                        // Connect
                        session.Open(sessionOptions);

                        // Synchronize files
                        SynchronizationResult synchronizationResult;
                        synchronizationResult = session.SynchronizeDirectories(SynchronizationMode.Remote, @"out/bz98r", WinSCP_Remote_BZ98R, true, true, SynchronizationCriteria.Either);

                        // Throw on any error
                        synchronizationResult.Check();

                        // Synchronize files 2
                        synchronizationResult = session.SynchronizeDirectories(SynchronizationMode.Remote, @"out/bzcc", WinSCP_Remote_BZCC, true, true, SynchronizationCriteria.Either);

                        // Throw on any error 2
                        synchronizationResult.Check();
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("Error: {0}", e);
                }
            }
        }

        private static void FileTransferred(object sender, TransferEventArgs e)
        {
            if (e.Error == null)
            {
                Console.WriteLine("Upload of {0} succeeded", e.FileName);
            }
            else
            {
                Console.WriteLine("Upload of {0} failed: {1}", e.FileName, e.Error);
            }

            if (e.Chmod != null)
            {
                if (e.Chmod.Error == null)
                {
                    Console.WriteLine(
                        "Permissions of {0} set to {1}", e.Chmod.FileName, e.Chmod.FilePermissions);
                }
                else
                {
                    Console.WriteLine(
                        "Setting permissions of {0} failed: {1}", e.Chmod.FileName, e.Chmod.Error);
                }
            }
            else
            {
                Console.WriteLine("Permissions of {0} kept with their defaults", e.Destination);
            }

            if (e.Touch != null)
            {
                if (e.Touch.Error == null)
                {
                    Console.WriteLine(
                        "Timestamp of {0} set to {1}", e.Touch.FileName, e.Touch.LastWriteTime);
                }
                else
                {
                    Console.WriteLine(
                        "Setting timestamp of {0} failed: {1}", e.Touch.FileName, e.Touch.Error);
                }
            }
            else
            {
                // This should never happen during "local to remote" synchronization
                Console.WriteLine(
                    "Timestamp of {0} kept with its default (current time)", e.Destination);
            }
        }

        private static Regex RemoveOdfComment = new Regex("//.*$", RegexOptions.IgnoreCase);

        private static Dictionary<string, string> BZCCFileFound = new Dictionary<string, string>();
        public static string GetBZCCFilePath(List<(string Path, string SavePath, bool Recursive, string ModOwnerMap, string ModOwnerAsset)> Dirs, string filename, out string modID)
        {
            return GetBZCCFilePath(Dirs, new string[] { filename }, out modID);
        }
        public static string GetBZCCFilePath(List<(string Path, string SavePath, bool Recursive, string ModOwnerMap, string ModOwnerAsset)> Dirs, string[] filenames, out string modID)
        {
            foreach (var Dir in Dirs)
            {
                foreach (string filename in filenames)
                {
                    string lookupKey = $"{(Dir.Recursive ? '*' : '-')}:{Dir.Path}:{filename.ToLowerInvariant()}";
                    if (BZCCFileFound.ContainsKey(lookupKey))
                    {
                        string path = BZCCFileFound[lookupKey];
                        if (!string.IsNullOrEmpty(path))
                        {
                            modID = Dir.ModOwnerAsset;
                            return path;
                        }

                    }
                    else
                    {
                        string path = Directory.EnumerateFiles(Dir.Path, filename, Dir.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).FirstOrDefault();
                        BZCCFileFound[lookupKey] = path;
                        if (!string.IsNullOrEmpty(path))
                        {
                            modID = Dir.ModOwnerAsset;
                            return path;
                        }
                    }
                }
            }

            modID = null;
            return null;
        }

        /*public static string GetBZCCFilePath(List<(string Path, bool Recursive, string ModOwnerMap, string ModOwnerAsset)> Dirs, string filename, out string modID)
        {
            foreach (var Dir in Dirs)
            {
                string path = Directory.EnumerateFiles(Dir.Path, filename, Dir.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).FirstOrDefault();
                if (!string.IsNullOrEmpty(path))
                {
                    modID = Dir.ModOwnerAsset;
                    return path;
                }
            }

            modID = null;
            return null;
        }*/

        public static HashSet<(string map, string path, string outPath, string mod)> GetBZCCMapListMP(List<(string Path, string SavePath, bool Recursive, string ModOwnerMap, string ModOwnerAsset)> Dirs)
        {
            HashSet<(string map, string path, string outPath, string mod)> MapList = new HashSet<(string map, string path, string outPath, string mod)>();

            foreach (var Dir in Dirs)
            {
                if (!Dir.Recursive)
                    continue; // skip these since we need folders to find maps

                string MultMissionFolder = Path.Combine(Dir.Path, "Missions", "Multiplayer");
                if (Directory.Exists(MultMissionFolder))
                {
                    foreach (string path in Directory.EnumerateFiles(MultMissionFolder, "*.inf", SearchOption.AllDirectories))
                    {
                        if (File.Exists(Path.ChangeExtension(path, ".bzn")))
                        {
                            // there is a BZN, it's obviously a map
                            string outPath = path.Replace(Dir.Path, Dir.SavePath);
                            MapList.Add((Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), path, outPath, Dir.ModOwnerMap));
                        }
                        else
                        {
                            // is this something fucking stupid? check the file
                            if (File.ReadAllText(path).ToUpperInvariant().Contains(@"[DESCRIPTION]"))
                            {
                                string outPath = path.Replace(Dir.Path, Dir.SavePath);
                                MapList.Add((Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), path, outPath, Dir.ModOwnerMap));
                            }
                        }
                    }
                }
            }

            return MapList;
        }

        public static HashSet<(string map, string path, string outPath, string mod)> GetBZCCMapListIA(List<(string Path, string SavePath, bool Recursive, string ModOwnerMap, string ModOwnerAsset)> Dirs)
        {
            HashSet<(string map, string path, string outPath, string mod)> MapList = new HashSet<(string map, string path, string outPath, string mod)>();

            foreach (var Dir in Dirs)
            {
                if (!Dir.Recursive)
                    continue; // skip these since we need folders to find maps

                string MultMissionFolder = Path.Combine(Dir.Path, "Missions", "Instant");
                if (Directory.Exists(MultMissionFolder))
                {
                    foreach (string path in Directory.EnumerateFiles(MultMissionFolder, "*.inf", SearchOption.AllDirectories))
                    {
                        string outPath = path.Replace(Dir.Path, Dir.SavePath);
                        MapList.Add((Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), path, outPath, Dir.ModOwnerMap));
                    }
                }
            }

            return MapList;
        }

        public static HashSet<(string map, string path, string mod)> GetBZCCMapList(List<(string Path, bool Recursive, string ModOwnerMap, string ModOwnerAsset)> Dirs)
        {
            HashSet<(string map, string path, string mod)> MapList = new HashSet<(string map, string path, string mod)>();

            foreach(var Dir in Dirs)
            {
                if (!Dir.Recursive)
                    continue; // skip these since we need folders to find maps

                string MultMissionFolder = Path.Combine(Dir.Path, "Missions", "Multiplayer");
                if(Directory.Exists(MultMissionFolder))
                {
                    foreach(string path in Directory.EnumerateFiles(MultMissionFolder, "*.inf", SearchOption.AllDirectories))
                    {
                        if (File.Exists(Path.ChangeExtension(path, ".bzn")))
                        {
                            // there is a BZN, it's obviously a map
                            MapList.Add((Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), path, Dir.ModOwnerMap));
                        }
                        else
                        {
                            // is this something fucking stupid? check the file
                            if (File.ReadAllText(path).ToUpperInvariant().Contains(@"[DESCRIPTION]"))
                            {
                                MapList.Add((Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), path, Dir.ModOwnerMap));
                            }
                        }
                    }
                }
            }

            return MapList;
        }

        private static Regex AnyHeader = new Regex("^\\[[^\\]]*\\]", RegexOptions.IgnoreCase);
        private static FileIniDataParser parser = new FileIniDataParser();
        private static string GetIniValue(string modINI, string header, string key)
        {
            parser.Parser.Configuration.CaseInsensitive = true;

            Regex TargetHeader = new Regex($"^\\[{header}\\]", RegexOptions.IgnoreCase);

            //try
            //{
            //    IniData data = parser.ReadFile(modINI);
            //    return data?[header]?[key]?.Trim('"');
            //}
            //catch (IniParser.Exceptions.ParsingException)
            {
                try
                {
                    string[] lines = File.ReadAllLines(modINI, Encoding.GetEncoding(1252));
                    IniData data = parser.Parser.Parse(string.Join("\r\n", lines.Select(dr => RemoveOdfComment.Replace(dr, string.Empty))));
                    var retVal = data?[header]?[key]?.Trim('"');
                    return retVal;
                }
                catch (IniParser.Exceptions.ParsingException)
                {
                    try
                    {
                        // try more agressive parsing
                        string[] RawIniLines = File.ReadAllLines(modINI, Encoding.GetEncoding(1252));
                        RawIniLines = RawIniLines.Select(dr => RemoveOdfComment.Replace(dr, string.Empty)).ToArray();
                        RawIniLines = RawIniLines.SkipWhile(line => !TargetHeader.IsMatch(line)).TakeWhile(line => !AnyHeader.IsMatch(line) || TargetHeader.IsMatch(line)).ToArray();
                        if (RawIniLines.Length == 0)
                            return null;
                        try { RawIniLines = RawIniLines.Where(line => line.Contains("=") && !line.StartsWith(";")).Distinct().Prepend(RawIniLines[0]).ToArray(); } catch { }

                        RawIniLines = RawIniLines.Select(line =>
                        {
                            if (line.StartsWith("["))
                            {
                                return line.Split(']')[0] + "]";
                            }
                            return line;
                        }).ToArray();

                        // TODO figure out if duplicate keys overwrite the old key or if the first key is used
                        HashSet<string> keys = new HashSet<string>();
                        RawIniLines = RawIniLines.Where(line =>
                        {
                            if (line.Contains("="))
                            {
                                return keys.Add(line.Split(new char[] { '=' }, 2)[0].Trim());
                            }
                            else if (line.Trim().StartsWith("["))
                            {
                                keys = new HashSet<string>();
                            }
                            return true;
                        }).ToArray();

                        IniData data = parser.Parser.Parse(string.Join("\r\n", RawIniLines));
                        var retVal = data?[header]?[key]?.Trim('"');
                        return retVal;
                    }
                    catch (IniParser.Exceptions.ParsingException ex)
                    {
                        return null;
                    }
                    catch (System.IO.FileNotFoundException)
                    {
                        return null;
                    }
                }
            }

            return null;
        }

        private static Dictionary<string, string> BZ98RFileFound = new Dictionary<string, string>();
        private static string GetFileBZ98R(List<(string Path, string ModID)> paths, string filename, out bool used_lang, out string mod_id, string lang = null)
        {
            used_lang = false;
            mod_id = "0";
            foreach (var path_ in paths)
            {
                used_lang = path_.Path.Contains("?LANG?");
                string path = path_.Path.Replace("?LANG?", lang ?? "en");
                mod_id = path_.ModID;
                if (Directory.Exists(Path.Combine(path)))
                {
                    string lookupKey = $"{path}:{filename.ToLowerInvariant()}";
                    if (BZ98RFileFound.ContainsKey(lookupKey))
                    {
                        string file = BZ98RFileFound[lookupKey];
                        if (file != null)
                            return file;
                    }
                    else
                    {
                        string file = Directory.EnumerateFiles(path, filename, SearchOption.AllDirectories).FirstOrDefault();
                        if (file != null && File.Exists(file))
                        {
                            BZ98RFileFound[lookupKey] = file;
                            return file;
                        }
                        else
                        {
                            BZ98RFileFound[lookupKey] = null;
                        }
                    }
                }
            }
            mod_id = "0";
            return null;
        }

        static Regex SplitScrewedUp = new Regex("[ \t]+");
        private static Dictionary<string, Vehicle> GetUnitList(List<(string Path, string ModID)> paths, string file)
        {
            Dictionary<string, Vehicle> Output = new Dictionary<string, Vehicle>();

            foreach (string lang in BZ98R_Langs)
            {
                string filename = GetFileBZ98R(paths, file, out _, out _, lang);
                if (!File.Exists(filename))
                    continue;
                string[] lines = File.ReadAllLines(filename);
                foreach (string line in lines)
                {
                    if (line.Trim().Length > 0 && !line.StartsWith(@"//"))
                    {
                        string ODF = SplitScrewedUp.Split(line, 4)[0].Trim();

                        string ModID;
                        GetFileBZ98R(paths, $"{ODF}.odf", out _, out ModID, lang); // get ModID of ODF

                        string DES_File = SplitScrewedUp.Split(line, 4)[1].Trim();
                        bool UsedLang;
                        // if the ODF is a stock ODF, search stock paths first for the DES to ignore any mod customization
                        string DES_File_Full = (ModID == "0") ? GetFileBZ98R(BZ98R_Paths.Concat(paths).ToList(), DES_File, out UsedLang, out _, lang) : GetFileBZ98R(paths, DES_File, out UsedLang, out _, lang);
                        string DES = null;
                        if (File.Exists(DES_File_Full))
                        {
                            byte[] rawDES = File.ReadAllBytes(DES_File_Full);
                            DES = lang == "ru" ? wind1251.GetString(rawDES).Trim() : wind1252.GetString(rawDES).Trim();
                        }
                        string Name = SplitScrewedUp.Split(line, 4)[3].Trim().TrimEnd(',');

                        if (!Output.ContainsKey(ODF)) Output[ODF] = new Vehicle(Name, ModID, new Dictionary<string, FileAndContents>());
                        Output[ODF].Description[UsedLang ? lang : "default"] = new FileAndContents(file: DES_File, content: DES);
                    }
                }
            }

            return Output;
        }

        // TODO Unescape HTML string or switch to CSQuery or DOM to property get workshopItemTitle text
        static bool GetSteamWorkshopData(string workshopId, out string name, out string image)
        {
            Thread.Sleep(1000 * 10);
            using (var http = new WebClient())
            {
                var reqString = $"http://steamcommunity.com/sharedfiles/filedetails/?id={workshopId}";
                byte[] rawData = http.DownloadData(reqString);
                var rawText = Encoding.UTF8.GetString(rawData);

                //var matches = System.Text.RegularExpressions.Regex.Matches(rawText, "<\\s*div\\s+class\\s*=\\s*\"workshopItemTitle\"\\s*>(.*)<\\s*/\\s*div\\s*>");
                //string name = null;
                /*name = null;
                if (matches.Count > 0)
                {
                    if (matches[0].Groups.Count > 1)
                    {
                        name = matches[0].Groups[1].Value.Trim();
                        name = HttpUtility.HtmlDecode(name);
                    }
                }*/


                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(rawText);
                //id=enlarged_image_carousel
                HtmlNode node_name = doc.DocumentNode.SelectSingleNode("//div[@class=\"workshopItemTitle\"]");
                HtmlNode node_image = doc.DocumentNode.SelectSingleNode("//img[@id=\"previewImageMain\"]");
                HtmlNode node_image2 = doc.DocumentNode.SelectSingleNode("//img[@id=\"previewImage\"]");

                name = null;
                if (node_name != null && !string.IsNullOrWhiteSpace(node_name.InnerText))
                {
                    name = node_name.InnerText;
                    name = HttpUtility.HtmlDecode(name);
                }
                image = null;
                if (node_image != null)
                {
                    image = node_image.GetAttributeValue("src", null);
                }
                else if (node_image2 != null)
                {
                    image = node_image2.GetAttributeValue("src", null);
                }

                return !rawText.Contains(@"There was a problem accessing the item.  Please try again.");
            }
        }

        static ulong? GeneratePerceptualHashFromHG2(string HeightMapFile)
        {
            using (FileStream fs = File.Open(HeightMapFile, FileMode.Open))
            {
                MapHG2 hg2 = new MapHG2(fs);

                uint Width = hg2.MapWidth * hg2.ZoneSize;
                uint Depth = hg2.MapDepth * hg2.ZoneSize;

                uint MinHeight = 0xFFF;
                uint MaxHeight = 0x000;

                for (uint x = 0; x < Width; x++)
                    for (uint z = 0; z < Depth; z++)
                    {
                        if (hg2[x, z] < MinHeight)
                            MinHeight = hg2[x, z];
                        if (hg2[x, z] > MaxHeight)
                            MaxHeight = hg2[x, z];
                    }

                float RangeHeight = MaxHeight - MinHeight;

                //using (Bitmap img = new Bitmap((int)Width, (int)Depth))
                {
                    SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32> img = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>((int)Width, (int)Depth);
                    for (uint z = 0; z < Depth; z++)
                    {
                        for (uint x = 0; x < Width; x++)
                        {
                            byte col = (byte)((hg2[x, Depth - 1 - z] - MinHeight) / RangeHeight * 256);
                            //img.SetPixel((int)x, (int)z, Color.FromArgb(col, col, col));
                            img[(int)x, (int)z] = new SixLabors.ImageSharp.PixelFormats.Rgba32(col, col, col);
                        }
                    }
                    //img.Save(Path.Combine("out", "bz98r", "mods", "0", $"{prop.Name}.png"));
                    //img.SaveAsPng(Path.Combine("out", "bz98r", "mods", "0", $"{prop.Name}.png"));

                    //if (!Directory.Exists(Path.Combine("out", "bz98r", "tmp_mods", "0")))
                    //    Directory.CreateDirectory(Path.Combine("out", "bz98r", "tmp_mods", "0"));
                    //img.SaveAsPng(Path.Combine("out", "bz98r", "tmp_mods", "0", $"{Path.GetFileNameWithoutExtension(HeightMapFile)}.png"));

                    //var hashAlgorithm = new AverageHash();
                    //var hashAlgorithm = new DifferenceHash();
                    var hashAlgorithm = new PerceptualHash();
                    ulong phash = hashAlgorithm.Hash(img);

                    return phash;
                }
            }
        }

        static readonly Regex vxtLine = new Regex(@"^(?<odf>[^ \t]+)[\t ]+(?<des>[^ \t]+)[\t ]+([^ \t]+)[\t ]+(?<name>.*)$");
        static MicroVehicle[] GetVehicleList(string path, JObject factionData, string modId)
        {
            List<MicroVehicle> Vehicles = new List<MicroVehicle>();
            string[] lines = File.ReadAllLines(path);

            foreach (string line in lines)
            {
                //string line_ = line.Trim();
                //while (line_.Contains("  "))
                //    line_ = line_.Replace("  ", " ");
                //string[] parts = line.Split(new char[] { '\t', ' ' }, 4);
                //if (line_.Length > 0 && !line_.StartsWith(@"//"))
                //{
                //    Vehicles.Add(new MicroVehicle(
                //        parts[0].ToLowerInvariant().Trim(),
                //        parts[1].ToLowerInvariant().Trim(),
                //        parts[3].Trim()));
                //}
                if (line.Trim().Length > 0 && !line.TrimStart().StartsWith(@"//"))
                {
                    Match m = vxtLine.Match(line);
                    string odfName = m.Groups["odf"].Value.ToLowerInvariant().Trim();
                    string factionId = odfName[0].ToString();
                    JObject data = factionData["data"] as JObject;
                    JObject remaps = factionData["remaps"] as JObject;
                    JObject odfs = factionData["odfs"] as JObject;
                    if (odfs.ContainsKey($"{modId}:{odfName}"))
                    {
                        factionId = odfs[$"{modId}:{odfName}"].Value<string>();
                    }
                    else if (remaps.ContainsKey($"{modId}:{odfName[0]}"))
                    {
                        factionId = remaps[$"{modId}:{odfName[0]}"].Value<string>();
                    }
                    if (!data.ContainsKey(factionId))
                    {
                        data[factionId] = new JObject() { { "firstMod", modId } }; // add temporary dummy data
                    }
                    Vehicles.Add(new MicroVehicle(
                        odfName,
                        m.Groups["des"].Value.ToLowerInvariant().Trim(),
                        m.Groups["name"].Value.Trim(),
                        factionId));
                }
            }

            return Vehicles.Count > 0 ? Vehicles.ToArray() : null;
        }
    }


    class Vehicle
    {
        [JsonProperty(PropertyName = "name")]
        public string Name { get; set; }

        [JsonProperty(PropertyName = "mod_id")]
        public string ModID { get; set; }

        [JsonProperty(PropertyName = "description")]
        public Dictionary<string, FileAndContents> Description { get; set; }

        public bool ShouldSerializeDescription()
        {
            return Description.Count > 0;
        }
        public Vehicle(string Name, string ModID, Dictionary<string, FileAndContents> Description) { this.Name = Name; this.ModID = ModID; this.Description = Description; }
    }

    class FileAndContents
    {
        public string file { get; set; }
        public string content { get; set; }
        public FileAndContents(string file, string content) { this.file = file; this.content = content; }
    }

    public sealed class UInt64HexStringJsonConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType)
        {
            return typeof(UInt64?).Equals(objectType);
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (value == null)
                writer.WriteNull();
            else
                writer.WriteValue($"{value:X16}");
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            //var str = reader.ReadAsString();
            var str = reader.Value;
            if (str == null)
                return null;
            return Convert.ToUInt64($"0x{str}", 16);
        }
    }

    public class MicroVehicle
    {
        public string odf { get; set; }
        public string des { get; set; }
        public string name { get; set; }
        public string faction { get; set; }
        public MicroVehicle(string odf, string des, string nam, string fac) { this.odf = odf; this.des = des; this.name = nam; this.faction = fac; }
    }

    class MapData
    {
        [JsonProperty(PropertyName = "hash_p", DefaultValueHandling = DefaultValueHandling.Ignore)]
        [JsonConverter(typeof(UInt64HexStringJsonConverter))]
        public UInt64? pHash { get; set; }

        [JsonProperty(PropertyName = "min")]
        public int Min { get; set; }

        [JsonProperty(PropertyName = "max")]
        public int Max { get; set; }

        [JsonProperty(PropertyName = "custom_type", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string CustomType { get; set; }

        [JsonProperty(PropertyName = "custom_type_name", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string CustomTypeName { get; set; }

        [JsonProperty(PropertyName = "type")]
        public string Type { get; set; }

        [JsonProperty(PropertyName = "parent_type")]
        public string ParentType { get; set; }

        [JsonProperty(PropertyName = "title")]
        public string Title { get; set; }

        [JsonProperty(PropertyName = "vehicles", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public HashSet<string> Vehicles { get; set; }

        [JsonProperty(PropertyName = "flags", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string[] Flags { get; internal set; }

        [JsonProperty(PropertyName = "mission_dll", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string MissionDll { get; internal set; }

        [JsonProperty(PropertyName = "bzcp_ignore", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool BZCP_Ignore { get; internal set; }

        // BZCP
        [JsonProperty(PropertyName = "bzcp_filters", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string[] BZCP_Filters { get; internal set; }

        [JsonProperty(PropertyName = "bzcp_type_fix", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string BZCP_TypeFix { get; internal set; }

        [JsonProperty(PropertyName = "bzcp_type_override", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string BZCP_TypeOverride { get; internal set; }

        [JsonProperty(PropertyName = "bzcp_auto_type_fix", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string BZCP_Auto_TypeFix { get; internal set; }

        [JsonProperty(PropertyName = "bzcp_auto_type_override", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string BZCP_Auto_TypeOverride { get; internal set; }
        [JsonProperty(PropertyName = "image_richpresence", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string BZCP_image_richpresence { get; internal set; }

        public bool ShouldSerializeVehicles()
        {
            return (Vehicles?.Count ?? 0) > 0;
        }
        public bool ShouldSerializeFlags()
        {
            return (Flags?.Length ?? 0) > 0;
        }
        public bool ShouldSerializeFilters()
        {
            return (BZCP_Filters?.Length ?? 0) > 0;
        }
        public MapData(int Min, int Max, string Type, string CustomType, string CustomTypeName, string Title, HashSet<string> Vehicles, string ParentType, string[] Flags, string MissionDll, bool Ignore, string[] Filters, string TypeFix, string TypeOverride, string AutoTypeFix, string AutoTypeOverride, string ImageRichpresence)
        {
            this.Min = Min;
            this.Max = Max;
            this.Type = Type;
            this.CustomType = CustomType;
            this.CustomTypeName = CustomTypeName;
            this.Title = Title;
            this.Vehicles = Vehicles;
            this.ParentType = ParentType;
            this.Flags = Flags;

            this.MissionDll = MissionDll;
            this.BZCP_Ignore = Ignore;
            this.BZCP_Filters = Filters;
            this.BZCP_TypeFix = TypeFix;
            this.BZCP_TypeOverride = TypeOverride;
            this.BZCP_Auto_TypeFix = AutoTypeFix;
            this.BZCP_Auto_TypeOverride = AutoTypeOverride;
            this.BZCP_image_richpresence = ImageRichpresence;
        }
    }

    class SearchPath
    {
        [JsonProperty(PropertyName = "path", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Path { get; set; }

        [JsonProperty(PropertyName = "recursive", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool Recursive{ get; set; }
    }
    class ModDescription
    {
        [JsonProperty(PropertyName = "workshop_removed", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool WorkshopRemoved { get; set; }

        [JsonProperty(PropertyName = "name", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Name { get; set; }

        [JsonProperty(PropertyName = "workshop_name", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string WorkshopName { get; set; }

        [JsonProperty(PropertyName = "description", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Description { get; set; }

        [JsonProperty(PropertyName = "type", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string Type { get; set; }

        [JsonProperty(PropertyName = "types", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public List<string> Types { get; set; }

        [JsonProperty(PropertyName = "dependencies", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public List<string> Dependencies { get; set; }

        //[JsonProperty(PropertyName = "search_order", DefaultValueHandling = DefaultValueHandling.Ignore)]
        //public List<string> SearchOrder { get; set; }

        [JsonProperty(PropertyName = "search_paths", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public List<SearchPath> SearchPaths { get; set; }

        [JsonProperty(PropertyName = "maps", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public List<string> Maps { get; set; }

        [JsonProperty(PropertyName = "iondriver_tags", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public HashSet<string> IonDriverTags { get; set; }

        public bool ShouldSerializeDependencies()
        {
            return (Dependencies?.Count ?? 0) > 0;
        }

        public bool ShouldSerializeTypes()
        {
            return (Types?.Count ?? 0) > 0;
        }

        public bool ShouldSerializeMaps()
        {
            return (Maps?.Count ?? 0) > 0;
        }

        public bool ShouldSerializeIonDriverTags()
        {
            return (IonDriverTags?.Count ?? 0) > 0;
        }
    }
}
