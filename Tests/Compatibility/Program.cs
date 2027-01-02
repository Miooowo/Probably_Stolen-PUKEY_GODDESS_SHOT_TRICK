// One process per game DLL. No Unity startup, player data or Steam required.
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;

if (args.Length != 3 || !(args[2] is "present" or "absent" or "repro"))
    throw new ArgumentException("Compatibility <Managed folder> <mod folder> present|absent|repro");
string managed = Path.GetFullPath(args[0]);
string dir = Path.GetFullPath(args[1]);
string modFile = Path.Combine(dir, "SaturdayTrick.dll");
string gameFile = Path.Combine(managed, "Assembly-CSharp.dll");
var context = AssemblyLoadContext.Default;
context.Resolving += (_, name) => {
    string file = Path.Combine(managed, name.Name + ".dll");
    return File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
};
var game = context.LoadFromAssemblyPath(gameFile);
var mod = context.LoadFromAssemblyPath(modFile);
var hook = game.GetType("ModHook", true);
var cassette = mod.GetType("SaturdayTrick.DemonsShot", true);
const BindingFlags Fields = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
bool saving = hook.GetEvent("OnGameSaving") != null;
Console.WriteLine("Game " + game.GetType("ModGameVersion")?.GetProperty("Current")?.GetValue(null));
Console.WriteLine("Assembly-CSharp " + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(gameFile))));
Console.WriteLine("SaturdayTrick " + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(modFile))));
Console.WriteLine("OnGameSaving " + (saving ? "present" : "absent"));
if (saving != (args[2] == "present")) throw new Exception("Unexpected game API");

var names = new List<string> { "OnModItemDirectoryInit", "OnShutterOpenedLate",
    "OnAfterhourArriveLate", "OnAfterhourLeaveEarly", "OnGameLoadedLate" };
if (saving) names.Add("OnGameSaving");
void AssertHandlers(int count)
{
    foreach (var name in names)
    {
        var field = hook.GetField(name, Fields) ?? throw new MissingFieldException("ModHook", name);
        var chain = (Delegate)field.GetValue(null);
        int actual = chain?.GetInvocationList().Count(d => d.Method.DeclaringType == cassette) ?? 0;
        if (actual != count) throw new Exception($"{name}: found {actual}, expected {count}");
    }
}
try
{
    for (int cycle = 1; cycle <= 2; ++cycle)
    {
        cassette.GetMethod("Enable", Fields).Invoke(null, null);
        if (args[2] == "repro") throw new Exception("Expected missing accessor exception");
        AssertHandlers(1);
        if (saving) ((Action)hook.GetField("OnGameSaving", Fields).GetValue(null))();
        cassette.GetMethod("Disable", Fields).Invoke(null, null);
        AssertHandlers(0);
        Console.WriteLine($"PASS cycle {cycle}, registered and removed {names.Count} handlers");
    }

    object[] parseArgs = {dir, null};
    dynamic manifest = game.GetType("ModLoader", true).GetMethod("ParseManifestForTools")
        .Invoke(null, parseArgs) ?? throw new Exception("Invalid manifest: " + parseArgs[1]);
    var versions = (List<string>)manifest.GameVersions;
    if ((bool)game.GetType("ModGameVersion", true).GetMethod("NeedsWarning").Invoke(null, new object[]{versions}))
        throw new Exception("Manifest version mismatch: " + string.Join(", ", versions));
    var assemblies = (List<string>)manifest.Assemblies;
    if (assemblies.Count != 1 || assemblies[0] != Path.GetFileName(modFile))
        throw new Exception("Unexpected mod assemblies");
    Console.WriteLine("PASS manifest " + manifest.ID + " " + manifest.ModVersion);
    var scan = game.GetType("ModScanner", true).GetMethod("Scan", Fields);
    // Outside Unity, ModLoader.Awake hasn't populated the list of engine assemblies.
    // Only allow shipped dependencies present in this build, plus the runtime facade.
    var references = Directory.EnumerateFiles(managed, "*.dll").Select(Path.GetFileNameWithoutExtension)
        .Where(n => n == "Assembly-CSharp" || n.StartsWith("Unity", StringComparison.Ordinal))
        .Append(Assembly.Load("netstandard").GetName().Name).ToArray();
    foreach (bool local in new[]{true, false})
    {
        dynamic result = scan.Invoke(null, new object[] {new[]{modFile}, references, dir, local});
        Console.WriteLine($"Scan local={local} methods={result.MethodsScanned} refused={result.Refused} " +
            $"capabilities={result.Capabilities.Count} pending={result.Pending.Count} findings={result.Findings.Count}");
        if (result.Refused || result.Error != null || result.Pending.Count != 0 ||
            result.Findings.Count != 0 || result.Capabilities.Count != 0)
            throw new Exception("Scan failure " + result.Error + " " + result.FormatFindings());
    }

    var helper = game.GetType("ModHelper", true);
    var get = helper.GetMethod("GetAfterhourLocation", new[]{typeof(string)});
    foreach (var (type, key, field) in new[]{("NightRoom", "Room", "room"), ("HellBar", "Id", "location")})
    {
        var target = mod.GetType("SaturdayTrick." + type, true);
        string id = (string)target.GetField(key, Fields).GetValue(null);
        var register = target.GetMethod("Register", Fields);
        register.Invoke(null, new object[register.GetParameters().Length]);
        var registered = target.GetField(field, Fields).GetValue(null);
        if (registered == null || get.Invoke(null, new object[]{id}) != registered)
            throw new Exception("Location not registered: " + id);
        Console.WriteLine("PASS registered " + id);
    }
    VerifyTextures();
    ExerciseBar();
    return 0;
}
catch (TargetInvocationException error) when (args[2] == "repro" &&
    error.InnerException is MissingMethodException missing && missing.Message.Contains("add_OnGameSaving"))
{
    Console.WriteLine("REPRODUCED " + error.InnerException);
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}

Type ModType(string name) => mod.GetType("SaturdayTrick." + name, true);

void VerifyTextures()
{
    var decode = ModType("WebpLossless").GetMethod("Decode", Fields);
    var keys = File.ReadAllLines(Path.Combine(dir, "WebpTextures.txt"));
    var items = Path.Combine(dir, "Textures", "Items");
    var required = new[]{"pgst_bar","pgst_bar_femme","pgst_bar_card","pgst_bar_focus","pgst_bar_talk",
                         "pgst_bar_pink","pgst_bar_ash","pgst_bar_strip","pgst_duel_stage","pgst_duel_ui"};
    if (required.Except(keys).Any() || keys.Distinct().Count() != keys.Length ||
        Directory.GetFiles(items, "*.webp").Length != keys.Length) throw new Exception("Bad WebP index");
    foreach (string key in keys)
    {
        var data = File.ReadAllBytes(Path.Combine(items, key + ".webp"));
        object[] dimensions = {data, 0, 0};
        byte[] rgba = (byte[])decode.Invoke(null, dimensions);
        int width = (int)dimensions[1], height = (int)dimensions[2];
        if (width <= 0 || height <= 0 || rgba.Length != checked(width * height * 4))
            throw new Exception("Bad pixels for " + key);
        if (required.Contains(key)) Console.WriteLine($"  {key} {width}x{height}");
    }
    Console.WriteLine($"PASS decoded {keys.Length} WebP textures with packaged decoder");
}

// Exercise the exact packaged DLL without Unity rendering, a save file or fake game types.
void ExerciseBar()
{
    const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    var rules = Activator.CreateInstance(ModType("Progression"), "normal");
    var xp = rules.GetType().GetMethod("Threshold", members).Invoke(rules, new object[]{12});
    var powers = Activator.CreateInstance(ModType("Souls"));
    var ranks = (int[])powers.GetType().GetField("Rank").GetValue(powers);
    ranks[7] = ranks[8] = ranks[9] = 1;
    ranks[15] = 3;
    var duel = Activator.CreateInstance(ModType("Duel"), new RouteRandom(), 20, rules, xp, 6, powers);
    var visit = Activator.CreateInstance(ModType("BarVisit"), members, null, new[]{duel}, null);
    object Read(string key) => duel.GetType().GetProperty(key, members).GetValue(duel);
    int frame = 0, credits = 240;
    bool Act(string action) => (bool)visit.GetType().GetMethod("Apply", members)
        .Invoke(visit, new object[]{Enum.Parse(ModType("BarAction"), action), ++frame});
    if (!Act("Talk") || !Act("Arrive") || !Act("Sip") || !Act("Continue") || !Act("Talk") ||
        Act("Sip") || !Act("Challenge") || (int)Read("Guest") != 1 || (int)Read("Player") != 1)
        throw new Exception("Opening drink did not carry over once");
    var table = visit.GetType().GetProperty("Table", members).GetValue(visit);
    void Move(string move, int slot = -1)
    {
        object[] parameters = {Enum.Parse(ModType("BarMove"), move), slot, credits, 0};
        if (!(bool)table.GetType().GetMethod("Choose", members).Invoke(table, parameters))
            throw new Exception("Move rejected: " + move);
        credits += (int)parameters[3];
    }
    for (int round = 1; round <= 18; round++)
    {
        int beforePour=credits, prize=(int)Read("Reward");
        Move("Pour");
        if (credits!=beforePour+prize) throw new Exception("Missing prize before cup selection");
        Move("Pick", 1);
        if (credits!=beforePour+prize+(int)Read("LastBonus")) throw new Exception("Unexpected drink payout");
        if (Read("Phase").ToString() != "Reveal") break;
        if ((int)Read("Excess")>0)
        {
            Move("Hand");
            while ((int)Read("Excess")>0)
            {
                int before=credits;
                Move("Discard",0);
                if (credits!=before+20) throw new Exception("Discard not paid exactly once");
            }
        }
        Move("Next");
        if (Read("Phase").ToString() == "Rule") Move("Agree");
    }
    if (!(bool)Read("BackRoom") || (int)Read("Guest") != 76 || (int)Read("Player") != 16 ||
        (int)Read("GuestLimit") != 66 || (int)Read("Round") != 7 || credits != 1226 ||
        (int)Read("LastXP") != 15) throw new Exception("Unexpected fixed route settlement");
    Console.WriteLine("PASS packaged DLL: one sip, 7 rounds, Overkill 76/66, player 16, 240 -> 1226, XP +15");

    var health=game.GetType("HealthData",true);
    var player=game.GetType("PlayerStore",true);
    if(health.GetMethod("IsAlcoholAddicted",Type.EmptyTypes)?.ReturnType!=typeof(bool) ||
        health.GetMethod("ConsumeAlcohol",new[]{typeof(int)})==null ||
        health.GetField("daysSinceAlcoholConsumption")?.FieldType!=typeof(int) ||
        player.GetField("healthData")?.FieldType!=health || player.GetField("startingPerks")==null)
        throw new Exception("Missing alcohol API");
    powers=Activator.CreateInstance(ModType("Souls"));
    ranks=(int[])powers.GetType().GetField("Rank").GetValue(powers);
    ranks[18]=1;
    duel=Activator.CreateInstance(ModType("Duel"), new RouteRandom(),20,rules,0,6,powers);
    duel.GetType().GetMethod("EnableAddiction",members).Invoke(duel,new object[]{0});
    table=Activator.CreateInstance(ModType("BarDuel"),members,null,new[]{duel},null);
    void Set(string key, int value)=>duel.GetType().GetProperty(key,members).SetValue(duel,value);
    if((int)Read("PlayerLimit")!=25)throw new Exception("Addiction cap");
    // All three drinks are worth five. Force both players to reach the limit.
    var rack=(Array)duel.GetType().GetField("rack",members).GetValue(duel);
    var strong=ModType("Bottle").GetMethod("Get").Invoke(null,new object[]{20,0});
    for(int i=0;i<3;i++)rack.SetValue(strong,i);
    Set("Player",20);Set("Guest",71);Set("Points",15);Set("Matches",3);
    int initial=credits;
    Move("Pour");
    Move("Pick",1);
    if(Read("Phase").ToString()!="Tie" || (int)Read("LastBonus")!=404 || credits!=initial+60+404 ||
        (int)Read("OverkillBonus")!=0 || (int)Read("LastXP")!=5 || (int)Read("XPFraction")!=75 ||
        (int)Read("AlcoholCover")!=4 || (bool)Read("BackRoom"))throw new Exception("Packaged tie reward");
    Move("Next");
    if(Read("Phase").ToString()!="Bottles" || (int)Read("Player")!=0 || (int)Read("Guest")!=0 ||
        (int)Read("Rematches")!=1 || (int)Read("XP")!=5 || (int)Read("GuestLimit")!=66 ||
        (int)Read("PlayerLimit")!=25 || credits!=initial+464)throw new Exception("Packaged rematch");
    Console.WriteLine("PASS packaged DLL: native alcohol API, 25/25 vs 76/66 tie, 60 + 404, no Overkill, auto-ready rematch.");

    powers=Activator.CreateInstance(ModType("Souls"));
    ranks=(int[])powers.GetType().GetField("Rank").GetValue(powers);
    duel=Activator.CreateInstance(ModType("Duel"),new RouteRandom(),20,rules,0,10,powers);
    int Story()=>(int)duel.GetType().GetField("Story",members).GetValue(duel);
    if(Story()!=3 || (int)Read("GuestLimit")!=78)throw new Exception("Missing fragment gate");
    ranks[22]=1;
    powers.GetType().GetField("ThirdKeyWins",members).SetValue(powers,10);
    duel=Activator.CreateInstance(ModType("Duel"),new RouteRandom(),20,rules,0,10,powers);
    if(Story()!=4 || (int)Read("GuestLimit")!=108)throw new Exception("Wrong first limit after unlock");

    table=Activator.CreateInstance(ModType("BarDuel"),members,null,new[]{duel},null);
    var proposals=(Array)ModType("Proposal").GetField("List",Fields).GetValue(null);
    var blessing=proposals.Cast<object>().Single(p=>p.GetType().GetField("Kind",members).GetValue(p).ToString()=="Blessing");
    duel.GetType().GetProperty("Active",members).SetValue(duel,blessing);
    rack=(Array)duel.GetType().GetField("rack",members).GetValue(duel);
    for(int i=0;i<3;i++)rack.SetValue(strong,i);
    var hand=Read("Hand");
    void AddCard(string name,int rank)=>hand.GetType().GetMethod("Add",members)
        .Invoke(hand,new object[]{Enum.Parse(ModType("Card"),name),rank});
    AddCard("Pair",1);AddCard("Liver",3);AddCard("Liver",3);
    Set("Player",2);
    Move("Pour");Move("Card",0);Move("Pick",0);Move("Pick",1);
    if((int)Read("Player")!=2 || (int)Read("Guest")!=5 || (int)Read("PlayerLimit")!=5 ||
        (int)Read("PendingXP")!=10)throw new Exception("Wrong Liver-adjusted challenge");
    Console.WriteLine("PASS packaged DLL: 78 locked, 108 after fragment, 5/5/5 with pair and two -3 Livers, player 2/5, guest 5, XP +10.");
    var stageRule=proposals.Cast<object>().Single(p=>p.GetType().GetField("Kind").GetValue(p).ToString()=="Triple");
    foreach(bool water in new[]{true,false})
    {
        powers=Activator.CreateInstance(ModType("Souls"));
        ranks=(int[])powers.GetType().GetField("Rank").GetValue(powers);
        ranks[0]=1;ranks[4]=2;
        duel=Activator.CreateInstance(ModType("Duel"),new RouteRandom(),20,rules,0,6,powers);
        table=Activator.CreateInstance(ModType("BarDuel"),members,null,new[]{duel},null);
        duel.GetType().GetProperty("Active",members).SetValue(duel,stageRule);
        rack=(Array)duel.GetType().GetField("rack",members).GetValue(duel);
        for(int i=0;i<3;i++)rack.SetValue(strong,i);
        hand=Read("Hand");
        AddCard("Bless",1);AddCard("Heaven",1);
        Set("Player",22);Set("PlayerLimit",80);
        Move("Pour");Move("Card",0);Move("Guide");Move("Close");Move("Pick",1);
        Move("Card",0);Move("Pick",0);
        duel.GetType().GetField("Heads",members).SetValue(duel,water);
        Move("Stop");
        int paid=credits;
        Move("Guide");Move("Close");
        if(credits!=paid)throw new Exception("Guide changed cash");
        Move("Pick",0);
        int Strength(int i)=>(int)duel.GetType().GetMethod("StrengthAt",members).Invoke(duel,new object[]{i});
        Console.WriteLine($"DLL Triple+Coin: {Strength(0)}, {Strength(1)}, {Strength(2)}; player 22 -> {Read("Player")}, XP {Read("PendingXP")}");
        if(Strength(0)!=(water?-3:9) || Strength(1)!=45 || Strength(2)!=15 ||
           (int)Read("Player")!=(water?19:31) || (int)Read("PendingXP")!=(water?0:9))
            throw new Exception("Coin or nearby glass mismatch");
    }
}

// Same deterministic inputs as FullBarRun in Tests/Counter/BarStoryTests.cs.
sealed class RouteRandom : Random
{
    public override int Next(int limit) => limit==100 ? 45 : limit==3 || limit==2 ? 1 : 0;
}
