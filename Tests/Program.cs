using WenXian.Sim;
using System.Diagnostics;
using System.Text.Json;
using static WenXian.Sim.World;
using static WenXian.Sim.Lore;
Console.OutputEncoding=System.Text.Encoding.UTF8;
var settings=new Rules(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"rules.json")));
if(args.Any(a=>a.Split('=',2)[0]=="--behavior-audit")){
    Environment.ExitCode=World.BehaviorAudit.Run(settings,args);
    return;
}
var argsMap=args.Select(s=>s.Split('=',2)).ToDictionary(x=>x[0],x=>x.Length>1?x[1]:"");
int Option(string k,int fallback)=>argsMap.TryGetValue("--"+k,out string? v)?int.Parse(v):fallback;
var output=argsMap.GetValueOrDefault("--out",Environment.CurrentDirectory);Directory.CreateDirectory(output);
if(argsMap.ContainsKey("--produce-audit")){World.AuditProduction(settings,argsMap,output);return;}
if(argsMap.ContainsKey("--livelihood-survey")){World.SurveyLivelihood(settings,Option("seed",418),Option("population",300),Option("size",128),Option("years",30),argsMap.ContainsKey("--cluster"));return;}
int count=0;
if(argsMap.ContainsKey("--livelihood-routes")){World.CheckLivelihoodRoutes(settings,Check);Console.WriteLine($"{count} travel checks passed");return;}
void Check(bool good,string note){if(!good)throw new Exception(note);++count;Console.WriteLine("PASS   "+note);}
if(argsMap.ContainsKey("--logic-repair")){World.CheckLogicRepair(settings,Check,output);Console.WriteLine($"{count} logic checks passed");return;}
if(argsMap.ContainsKey("--ore-knowledge")){World.CheckOreKnowledge(settings,Check);Console.WriteLine($"{count} ore knowledge checks passed");return;}
if(argsMap.TryGetValue("--observe-founding",out var observed)){
    World.ObservePublicFounding(Storage.Decode(File.ReadAllBytes(observed),settings),Option("years",60));return;
}
if(argsMap.ContainsKey("--public-founding")){World.CheckPublicFounding(settings,Check);Console.WriteLine($"{count} public founding checks passed");return;}
if(argsMap.ContainsKey("--foothill-survey")){World.CheckFoothillSurvey(settings,Check);Console.WriteLine($"{count} foothill survey checks passed");return;}
if(argsMap.ContainsKey("--ore-observe")){World.ObserveOreKnowledge(settings,Option("seed",207),Option("population",300),Option("years",100));return;}
if(argsMap.ContainsKey("--livelihood")){World.CheckLivelihood(settings,Check);Console.WriteLine($"{count} livelihood checks passed");return;}
if(argsMap.ContainsKey("--narrative")){World.CheckNarrative(settings,Check);Console.WriteLine($"{count} narrative checks passed");return;}
if(argsMap.ContainsKey("--knowledge")){World.CheckKnowledge(settings,Check);Console.WriteLine($"{count} knowledge checks passed");return;}
if(argsMap.ContainsKey("--reunions")){World.CheckReunions(settings,Check);Console.WriteLine($"{count} reunion checks passed");return;}
if(argsMap.ContainsKey("--herb-journey")){World.CheckHerbJourney(settings,Check);Console.WriteLine($"{count} herb journey checks passed");return;}
if(argsMap.ContainsKey("--treasury")){TreasuryTests.Run(settings,Check);World.CheckTreasuryExchange(settings,Check);PillFateTests.Run(settings,Check);Console.WriteLine($"{count} treasury checks passed");return;}
if(argsMap.ContainsKey("--heart-trade")){World.CheckHeartTrade(settings,Check,output);Console.WriteLine($"{count} heart trade checks passed");return;}
if(argsMap.ContainsKey("--produce")){World.CheckProduceResources(settings,Check);Console.WriteLine($"{count} produce checks passed");return;}
if(argsMap.ContainsKey("--logging")){LoggingTests.Run(settings,Check);Console.WriteLine($"{count} logging checks passed");return;}
if(argsMap.ContainsKey("--forest-growth")){World.CheckForestGrowth(settings,Check,output);Console.WriteLine($"{count} forest growth checks passed");return;}
if(argsMap.ContainsKey("--court-gathering")){World.CheckCourtGathering(settings,Check);Console.WriteLine($"{count} court gathering checks passed");return;}
if(argsMap.ContainsKey("--array-life")){World.CheckArrayLife(settings,Check,Option("runs",30));Console.WriteLine($"{count} array life checks passed");return;}
if(argsMap.ContainsKey("--sect-arrays")){World.CheckArrays(settings,Check,output);Console.WriteLine($"{count} sect array checks passed");return;}
if(argsMap.ContainsKey("--timeline")){TimelineTests.Run(settings,Check);Console.WriteLine($"{count} timeline checks passed");return;}
if(argsMap.ContainsKey("--meet")){
    MeetTests.Run(settings,Check);World.CheckMeetTravel(settings,Check);MeetFightTests.Run(settings,Check);
    if(Option("runs",0)>0)MeetTests.Series(settings,Check,Option("runs",0));
    Console.WriteLine($"{count} meet checks passed");return;
}
if(argsMap.ContainsKey("--sect-flags")){SectFlagTests.Run(settings,Check,output);return;}
if(argsMap.ContainsKey("--placement-ground")){World.CheckPlacementGround(settings,Check);return;}
if(argsMap.ContainsKey("--sample-relics")){try{World.SampleRelics(settings,output);}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}return;}
if(argsMap.ContainsKey("--relic-fights")){try{World.RelicFights(settings,Check,argsMap.ContainsKey("--fresh"));Console.WriteLine($"{count} field checks passed");}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}return;}
if(argsMap.ContainsKey("--relics")){try{World.RelicChecks(settings,Check);Console.WriteLine($"{count} high relic checks passed");}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}return;}
if(argsMap.ContainsKey("--relic-natural")){World.NaturalForge(settings,output,Option("seed",418),Option("population",140),Option("years",120),Option("size",96),argsMap.ContainsKey("--founders"),argsMap.ContainsKey("--ward-audit"),argsMap.ContainsKey("--ward-carriers"));return;}
if(argsMap.ContainsKey("--fixed-arts")){World.CheckFixedArts(settings,Check);Console.WriteLine($"{count} fixed art checks passed");return;}
if(argsMap.ContainsKey("--manuals")){try{World.TestBooks(settings,Check,output);Console.WriteLine($"{count} manual checks passed");}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}return;}
if(argsMap.ContainsKey("--specials")){World.CheckSpecials(settings,Check);Console.WriteLine($"{count} joint checks passed");return;}
World Fresh(int pop=30)=>new(418,pop,settings);
World Scenario(int seed,int population,Dictionary<string,double>? config=null){
    if(!argsMap.ContainsKey("--maps"))return new World(seed,population,settings,config);
    int count=Option("maps",3),width=Option("width",128),height=Option("height",128);
    if(count is <1 or >5)throw new ArgumentException("--maps must be between 1 and 5");
    var maps=Enumerable.Range(0,count).Select(i=>Region.Generate(seed,i,width,height)).ToArray();
    return new World(seed,population,settings,config,maps,Option("origin",1)-1);
}
if(argsMap.ContainsKey("--patrols")){World.TestPatrols(settings,Check);return;}
if(argsMap.ContainsKey("--mountain-gates")){World.CheckMountainGates(settings,Check);Console.WriteLine($"{count} mountain gate checks passed");return;}
if(argsMap.ContainsKey("--mountain-goods")){World.CheckMountainGoods(settings,Check);Console.WriteLine($"{count} mountain goods checks passed");return;}
if(argsMap.ContainsKey("--mountain-life")){World.TestMountainWildlife(settings,Check);Console.WriteLine($"{count} mountain wildlife checks passed");return;}
if(argsMap.ContainsKey("--ore-fields")){
    World.CheckOreFields(settings,Check,output);
    Console.WriteLine($"{count} ore field checks passed");return;
}
if(argsMap.ContainsKey("--mine-valleys")){
    World.CheckMineValleys(settings,Check,Option("wide",0));
    Console.WriteLine($"{count} mine valley checks passed");return;
}
if(argsMap.ContainsKey("--valley")){
    GeographyTests.Run(settings,Check);
    GeographyTests.Valleys(settings,Check);
    Console.WriteLine($"{count} terrain checks passed");return;
}
if(argsMap.ContainsKey("--wilds")){try{World.TestWilds(settings,Check,output);Console.WriteLine($"{count} wilds checks passed");}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}return;}
if(argsMap.ContainsKey("--medicine")){
    try{World.CheckMedicine(settings,Check,output);Console.WriteLine($"{count} medicine checks passed");}
    catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
    return;
}
if(argsMap.ContainsKey("--names")){World.CheckNames(settings,Check,Option("wide",0));Console.WriteLine($"{count} names checks passed");return;}
if(argsMap.ContainsKey("--life")){
    World.CheckLifeLedger(settings,Check,output);
    if(Option("years",0)>0)World.SurveyLifeRecords(settings,Check,output,Option("seed",418),Option("population",120),Option("years",150));
    Console.WriteLine($"{count} life checks passed");return;
}
if(argsMap.ContainsKey("--rules")){RuleTests.Run(settings,Check,output);Console.WriteLine($"{count} rules checks passed");return;}
if(argsMap.ContainsKey("--population-limit")){PopulationTests.Run(settings,Check);Console.WriteLine($"{count} population checks passed");return;}
if(argsMap.ContainsKey("--fate")){
    try{World.CheckFate(settings,Check);Console.WriteLine($"{count} fate checks passed");}
    catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
    return;
}
if(argsMap.ContainsKey("--storage")){StorageTests.Run(settings,Check,output);Console.WriteLine($"{count} storage checks passed");return;}
if(argsMap.TryGetValue("--verify-world",out var archivePath)){
    var w=Storage.Read(archivePath,settings);
    var same=Storage.Decode(Storage.Encode(w),settings);
    Check(Storage.Hash(w)==Storage.Hash(same),"sample decode, re-encode and reload");
    w.Advance(Year);same.Advance(Year);
    Check(Storage.Hash(w)==Storage.Hash(same),"sample continuation for another year");
    Console.WriteLine($"world {w.Tick} years={w.Tick/Year} people={w.People.Count} wars={w.CampaignSeq} weapons={w.People.Count(p=>p.Wearing(BodySlot.Weapon)!=null)}");
    return;
}
if(argsMap.ContainsKey("--disposition")){CheckDisposition(settings,Check,output);Console.WriteLine($"{count} disposition checks passed");return;}
if(argsMap.ContainsKey("--natures")){CheckNatures(settings,Check,output);Console.WriteLine($"{count} nature checks passed");return;}
if(argsMap.ContainsKey("--aspirations")){CheckAspirations(settings,Check);Console.WriteLine($"{count} aspiration checks passed");return;}
if(argsMap.ContainsKey("--behavior")){CheckBehavior(settings,Check,output);Console.WriteLine($"{count} behavior checks passed");return;}
if(argsMap.ContainsKey("--founding")){CheckFounding(settings,Check);Console.WriteLine($"{count} founding checks passed");return;}
if(argsMap.ContainsKey("--court-nature")){CheckCourtNature(settings,Check,output);Console.WriteLine($"{count} court nature checks passed");return;}
if(argsMap.ContainsKey("--social-nature")){CheckSocialNature(settings,Check,output);Console.WriteLine($"{count} social nature checks passed");return;}
if(argsMap.ContainsKey("--outing-survey")){SurveyOutings(settings,Check,Option("years",12),Option("seed",418),Option("population",180));return;}
if(argsMap.ContainsKey("--ramble-survey")){World.SurveyRambles(settings,Check,Option("years",20),Option("seed",777),Option("population",245));return;}
if(argsMap.ContainsKey("--rambles")){World.CheckRambles(settings,Check);Console.WriteLine($"{count} ramble checks passed");return;}
if(argsMap.ContainsKey("--spatial-index")){World.CheckSpatialIndexes(settings,Check);Console.WriteLine($"{count} spatial index checks passed");return;}
if(argsMap.ContainsKey("--passages")){World.CheckPassages(settings,Check);Console.WriteLine($"{count} passage checks passed");return;}
if(argsMap.ContainsKey("--idle-life")){World.CheckIdleLife(settings,Check);Console.WriteLine($"{count} idle life checks passed");return;}
if(argsMap.ContainsKey("--leisure-ground")){World.CheckLeisureGround(settings,Check);Console.WriteLine($"{count} leisure ground checks passed");return;}
void TestOutings(){
    CheckOutingSect(settings,Check);
    CheckOutingGifts(settings,Check);
    CheckRaidLoot(settings,Check);
    CheckRaids(settings,Check);
    OutingTreasureTests.Run(settings,Check);
    CheckOutings(settings,Check);
    World.CheckRambles(settings,Check);
}
if(argsMap.ContainsKey("--raids")){CheckRaidLoot(settings,Check);CheckRaids(settings,Check);Console.WriteLine($"{count} raid checks passed");return;}
if(argsMap.ContainsKey("--outings")){TestOutings();Console.WriteLine($"{count} outing checks passed");return;}
if(argsMap.ContainsKey("--moments")){MomentTests.Run(settings,Check);Console.WriteLine($"{count} moment checks passed");return;}
if(argsMap.ContainsKey("--life-ten")){CheckLifeTen(settings,Check);return;}
if(argsMap.ContainsKey("--life-mind")){
    settings.Default["visitors"]=settings.Default["shopChance"]=settings.Default["sectChance"]=0;
    settings.Default["pillPrice"]=1000000;
    MindTests.Run(settings,Check,output);
    return;
}
if(argsMap.ContainsKey("--life-survey")){LifeSurvey.Run(settings,Option("years",20),Option("seed",418));return;}
if(argsMap.ContainsKey("--two-way")){
    // Standalone test process only. Long controls may outlast this cohort.
    if(argsMap.ContainsKey("--heaven-life")){
        settings.Default["heavenLife"]=Option("heaven-life",-1);
        settings.Validate(settings.Default);
    }
    TwoWayTests.Run(settings,Option("population",10000),Option("ticks",1000),
        Option("pace10",(int)Math.Round(10*settings.Default["pace"])),Option("report",100),
        Option("require",0),Option("save",0),argsMap.ContainsKey("--vertical"),
        fatigue:Enum.Parse<NarrowField.StartFatigue>(argsMap.GetValueOrDefault("--fatigue","Fresh"),true),
        interval:Option("checkpoint-every",0),output:output);
    return;
}
if(argsMap.ContainsKey("--narrow")){NarrowTests.Run(settings,Option("population",10000),Option("ticks",1000),Option("pace10",7),Option("report",100),Option("require",0),Option("save",0),argsMap.ContainsKey("--packed"));return;}
if(argsMap.ContainsKey("--traffic")){TrafficTests.Run(settings,Check,output);return;}
if(argsMap.ContainsKey("--shoreline")){World.TestShoreline(settings,Check,Option("runs",8));return;}
if(argsMap.TryGetValue("--shoreline-world",out var shorelinePath)){
    World.AuditShoreline(Storage.Read(shorelinePath,settings),settings,Path.GetFileName(shorelinePath),Option("ticks",World.Year),Check);
    return;
}
if(argsMap.ContainsKey("--mine-traffic")){MineTrafficTests.Run(settings,Check);Console.WriteLine($"{count} mine traffic checks passed");return;}
if(argsMap.ContainsKey("--construction-terrain")){ConstructionTerrainTests.Run(settings,Check);Console.WriteLine($"{count} terrain construction checks passed");return;}
if(argsMap.ContainsKey("--construction")){ConstructionTests.Run(settings,Check,Option("rounds",20));Console.WriteLine($"{count} construction checks passed");return;}
if(argsMap.ContainsKey("--courts")){
    try{
        if(argsMap.ContainsKey("--natural"))World.CourtSurvey(settings,Check,Option("years",80),Option("seed",184),Option("population",80),argsMap.ContainsKey("--accelerated"),argsMap.ContainsKey("--prosperity"));
        else World.CheckCourts(settings,Check,output);
        Console.WriteLine($"{count} courts checks passed");
    }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
    return;
}
if(argsMap.ContainsKey("--court-rights")){CourtRightsTests.Run(settings,Check);Console.WriteLine($"{count} court rights checks passed");return;}
if(argsMap.ContainsKey("--league-wars")){LeagueTests.RepeatedWars(settings,Check);return;}
if(argsMap.ContainsKey("--leagues")){LeagueTests.Run(settings,Check);Console.WriteLine($"{count} league checks passed");return;}
if(argsMap.ContainsKey("--diplomacy")){World.CheckDiplomacy(settings,Check);Console.WriteLine($"{count} diplomacy checks passed");return;}
if(argsMap.ContainsKey("--sect-gifts")){World.CheckSectGifts(settings,Check,output);Console.WriteLine($"{count} sect-gifts checks passed");return;}
if(argsMap.TryGetValue("--league-years",out var yearsFile)){
    var sim=Storage.Decode(File.ReadAllBytes(yearsFile),settings);
    for(int i=1;i<=Option("years",100);i++){
        sim.Advance(Year);
        if(i%10!=0)continue;
        var reloaded=Storage.Decode(Storage.Encode(sim),settings);
        Check(Storage.Hash(sim)==Storage.Hash(reloaded),$"year {sim.Tick/Year} pop {sim.People.Count} courts {sim.Sects.Count} leagues {sim.Leagues.Count} wars {sim.CampaignSeq} aided {sim.Annals.Count(e=>e.War?.Aid.Length>0)}");
        sim=reloaded;
    }
    return;
}
void CheckDynasty(){
    World.CheckDiplomacy(settings,Check);
    LeagueTests.Run(settings,Check);
    CourtRightsTests.Run(settings,Check);
    SuccessionTests.Run(settings);
    RealmTests.Run(settings,Check);
    DynastyTests.Run(settings,Check,output);
    FreeWarTests.Run(settings,Check,output);
    BowTests.Run(settings,Check,output);
    MarchWarTests.Run(settings,Check,output);
    RoutWarTests.Run(settings,Check,output);
    LiveFightTests.Run(settings,Check,output);
}
if(argsMap.ContainsKey("--friends")){CheckFriendships(settings,Check,output);Console.WriteLine($"{count} friendship checks passed");return;}
if(argsMap.ContainsKey("--thoughts")){ThoughtTests.Run(settings,Check,Path.Combine(output,"心声全录.csv"));Console.WriteLine($"{count} thought checks passed");return;}
if(argsMap.ContainsKey("--house-war")){HouseWarTests.Run(settings,Check,output);Console.WriteLine($"{count} house war checks passed");return;}
if(argsMap.ContainsKey("--rout-war")){RoutWarTests.Run(settings,Check,output);Console.WriteLine($"{count} rout war checks passed");return;}
if(argsMap.ContainsKey("--march-war")){MarchWarTests.Run(settings,Check,output);Console.WriteLine($"{count} march war checks passed");return;}
if(argsMap.ContainsKey("--free-war")){FreeWarTests.Run(settings,Check,output);Console.WriteLine($"{count} free war checks passed");return;}
if(argsMap.ContainsKey("--crowd-sense")){CrowdSenseTests.Run(settings,Check);Console.WriteLine($"{count} crowd checks passed");return;}
if(argsMap.ContainsKey("--spell-seals")){World.TestSpellSeals(settings,Check);return;}
if(argsMap.ContainsKey("--live-fight")){LiveFightTests.Run(settings,Check,output);return;}
if(argsMap.ContainsKey("--realm-hits")){RealmHitTests.Survey(settings,Check,output,Option("runs",512));return;}
if(argsMap.ContainsKey("--trio-hunt")){World.CheckTrioHunt(settings,Check);Console.WriteLine($"{count} trio hunt checks passed");return;}
if(argsMap.ContainsKey("--spacing")){World.TestRangedSpacing(settings,Check);Console.WriteLine($"{count} spacing checks passed");return;}
if(argsMap.ContainsKey("--dynasty")){CheckDynasty();return;}
void CheckControl(){
    PossessionTests.Run(settings,Check);
    PlayerBattleTests.Run(settings,Check);
    DivineEditorTests.Run(settings,Check);
}
if(argsMap.ContainsKey("--free-orders")){CheckFreeOrders(settings,Check);Console.WriteLine($"{count} free orders checks passed");return;}
if(argsMap.ContainsKey("--greeting")){CheckGreeting(settings,Check);Console.WriteLine($"{count} greeting checks passed");return;}
if(argsMap.ContainsKey("--realm-flight")){CheckRealmFlight(settings,Check);Console.WriteLine($"{count} realm flight checks passed");return;}
if(argsMap.ContainsKey("--combat-flight")){CheckCombatFlight(settings,Check);Console.WriteLine($"{count} combat flight checks passed");return;}
if(argsMap.ContainsKey("--flight-recovery")){CheckFlightRecovery(settings,Check);FlightTests.Run(settings,Check);Console.WriteLine($"{count} flight recovery checks passed");return;}
if(argsMap.ContainsKey("--border-flight")){CheckBorderFlight(settings,Check);Console.WriteLine($"{count} border flight checks passed");return;}
if(argsMap.ContainsKey("--possession")){CheckPossessionOrders(settings,Check);CheckFreeOrders(settings,Check);Console.WriteLine($"{count} possession checks passed");return;}
if(argsMap.ContainsKey("--m6")){CheckControl();Console.WriteLine($"{count} M6 checks passed");return;}
if(argsMap.ContainsKey("--court-lives")){
    bool fast=argsMap.ContainsKey("--accelerated");
    int courtSeed=Option("seed",fast?184:418),size=Option("size",fast?192:128);
    var startRules=new Dictionary<string,double>(settings.Default);
    if(fast){
        startRules["visitorLine"]=Option("visitor-line",160);startRules["purse"]=1000;
        startRules["life0"]=70;startRules["life1"]=50;startRules["life2"]=100;
        startRules["sectChance"]=10;startRules["annual"]=250;startRules["buildMonths"]=3;
        if(argsMap.ContainsKey("--millennium")){
            // The accelerated history fixture needs several courts close
            // enough to meet on a 64-cell map. Ordinary worlds keep defaults.
            startRules["sectSpacing"]=21;startRules["sectSupport"]=12;
            startRules["disciples"]=10;startRules["sectChance"]=30;
        }
    }
    settings.Validate(startRules);
    var sim=argsMap.TryGetValue("--from-court-save",out string? input)
        ?Storage.Decode(File.ReadAllBytes(input),settings)
        :new World(courtSeed,Option("population",fast?120:300),settings,startRules,[Region.Generate(courtSeed,0,size,size)]);
    Console.WriteLine($"Seed {sim.Seed}, {sim.Maps[0].Width} x {sim.Maps[0].Height}, start={sim.Tick}, no interventions");
    Console.WriteLine(string.Join(" ",sim.Config.Where(pair=>pair.Value!=settings.Default[pair.Key]).Select(pair=>$"{pair.Key}={pair.Value}")));
    int years=Option("years",fast?250:1000);
    if(sim.Tick>=years*Year)throw new ArgumentException("End year must be after the starting save.");
    int peak=sim.Sects.Count;
    while(sim.Tick<years*Year){
        long n=Math.Min(years,(sim.Tick/Year/50+1)*50);
        while(sim.Tick<n*Year){
            sim.Advance(Math.Min(Year,n*Year-sim.Tick));
            peak=Math.Max(peak,sim.Sects.Count);
        }
        var bytes=Storage.Encode(sim);
        var restored=Storage.Decode(bytes,settings);
        Check(Storage.Hash(sim)==Storage.Hash(restored),$"year {n}, population {sim.People.Count}, founded {sim.Dynasties.Count}, living {sim.Sects.Count}, wars {sim.CampaignSeq}, annals {sim.Annals.Count}");
        File.WriteAllBytes(Path.Combine(output,"courts-"+n+".wxs"),bytes);
        if(n==years){sim=restored;break;}
        sim.Advance(Year);restored.Advance(Year);
        Check(Storage.Hash(sim)==Storage.Hash(restored),"same next year after reloading");
        sim=restored;
        peak=Math.Max(peak,sim.Sects.Count);
        if(argsMap.ContainsKey("--until-fall")&&sim.Dynasties.Count>sim.Sects.Count&&sim.Sects.Count>0)break;
    }
    var fallen=sim.Dynasties.Keys.Where(id=>sim.CourtById(id)==null).ToArray();
    Console.WriteLine($"peak concurrent courts at yearly checks={peak}, extinct={fallen.Length}");
    Check(peak>=2,"autonomous coexistence of multiple courts");
    Check(fallen.Length>0&&sim.Sects.Count>0,"autonomous foundation, survival and extinction");
    int bonds=0;
    foreach(int id in fallen){
        var book=sim.Chronicle(court:id).ToArray();
        Check(book.Any(e=>e.Court==id&&e.Category is "开宗" or "分宗")&&book.Count(e=>e.Court==id&&e.Category=="灭宗")==1,$"court {id} has its founding and a single end");
        foreach(var e in book.Where(e=>e.ForeignAffair()&&e.Peer!=0)){
            Check(sim.Chronicle(court:e.Court==id?e.Peer:e.Court).Contains(e),$"court {id} shares its historical {e.Kind} with counterpart");
            bonds++;
        }
    }
    Console.WriteLine($"extinct={fallen.Length}, two-party records={bonds}");
    return;
}
if(argsMap.TryGetValue("--court-preview",out var previewFile)){CourtPreview.Build(settings,previewFile,Option("seed",1612));return;}
if(argsMap.ContainsKey("--realm")){RealmTests.Run(settings,Check);return;}
if(argsMap.ContainsKey("--field-routes")){
    var failures=new List<Exception>();
    foreach(var suite in new Action<Rules,Action<bool,string>>[]{BrushTests.Run,MotionTests.Run,FlightTests.Run,AtlasTests.Run}){
        var fieldRules=new Rules(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"rules.json")));
        fieldRules.Default["visitors"]=fieldRules.Default["shopChance"]=fieldRules.Default["sectChance"]=0;
        fieldRules.Default["pillPrice"]=1000000;
        try{suite(fieldRules,Check);}
        catch(Exception failure){failures.Add(failure);Console.Error.WriteLine(suite.Method.DeclaringType?.Name+" failed: "+failure);}
    }
    if(failures.Count!=0)throw new AggregateException(failures);
    Console.WriteLine($"{count} terrain and movement checks passed");return;
}
if(argsMap.ContainsKey("--field-scenes")){
    GeographyTests.Run(settings,Check);
    foreach(string name in new[]{"Sample","CourtPreview","Millennium"}){
        var scenePath=Path.Combine(argsMap["--data"],name+".wxs");
        var world=Storage.Read(scenePath,settings);
        Check(world.Maps.Length>0&&world.Maps.All(m=>m.Wild&&m.Cells.Length==m.Width*m.Height),name+" uses current terrain");
        var saved=Storage.Decode(Storage.Encode(world),settings);
        world.Advance(5);saved.Advance(5);
        Check(Storage.Hash(world)==Storage.Hash(saved),name+" save, reload and continue");
    }
    Console.WriteLine($"{count} field scene checks passed");return;
}
if(argsMap.ContainsKey("--settlement")){SettlementTests.Run(settings,Check,output);Console.WriteLine(count+" settlement checks passed");return;}
if(argsMap.TryGetValue("--settlement-replay",out var file)){
    var w=Storage.Decode(File.ReadAllBytes(file),settings);
    var saved=Storage.Hash(w);
    var clone=Storage.Decode(Storage.Encode(w),settings);
    Check(w.Wild&&w.Maps.All(m=>m.Wild&&m.Cells.Length==m.Width*m.Height),"wilderness with no town paths");
    Check(Storage.Hash(clone)==saved,"current save fingerprint");
    Console.WriteLine($"year={w.Tick/Year} population={w.People.Count} rank1+={w.People.Count(p=>p.Rank>=1)} settled={w.People.Count(p=>p.Settled)} caves={w.Caves.Count} sects={w.Sects.Count} fundraising={w.Funds.Count} openFairs={w.Fairs.Count(f=>f.Open)} mines={w.Mines.Count} flags={w.Mines.Values.Sum(v=>v.Flags.Count)}");
    foreach(var s in w.Sects.Values)Console.WriteLine($"{s.Name} members={s.Roster.Count} disciples={s.Disciples} beds={s.Used(Hall.Dorm)}/{s.Count(Hall.Dorm)*20} buildings={s.Buildings.Count} cells={s.Land.Count} stones={s.Stones}");
    long replayTicks=Option("years",1)*Year;
    w.Advance(replayTicks);clone.Advance(replayTicks);
    Check(Storage.Hash(w)==Storage.Hash(clone)&&saved!=Storage.Hash(w),"continued identical full state, ticks "+replayTicks);
    Check(Storage.Hash(Storage.Decode(Storage.Encode(w),settings))==Storage.Hash(w),"continued state saves and reloads");
    return;
}
if(argsMap.ContainsKey("--world-sizes")){
    WorldSizeTests.Run(settings,Check,Option("maps",1));return;
}
if(argsMap.TryGetValue("--sample",out var demoFile)){
    var demo=new World(418,300,settings,maps:[Region.Generate(418,0,128,128)]);
    foreach(var p in demo.People.Take(5))demo.Star(p);
    var timer=Stopwatch.StartNew();
    void SampleYears(int years){
        for(int j=0;j<years;j+=10){
            demo.Advance(Math.Min(10,years-j)*Year);
            if(demo.Tick%(50*Year)==0)Console.WriteLine($"Year {demo.Tick/Year}: population={demo.People.Count} homes={demo.Caves.Count} sects={demo.Sects.Count} flags={demo.Mines.Values.Sum(v=>v.Flags.Count)} time={timer.Elapsed.TotalSeconds:F1}s");
        }
    }
    SampleYears(380);
    foreach(var p in demo.People.OrderBy(p=>p.End).Take(6))p.Star=true;
    SampleYears(70);
    foreach(var p in demo.People.Where(p=>p.Arts.Count>0||p.Rank>=2).OrderByDescending(p=>p.Arts.Count).Take(3))p.Star=true;
    var data=Storage.Encode(demo);
    Check(Storage.Hash(demo)==Storage.Hash(Storage.Decode(data,settings)),"sample roundtrip");
    Check(demo.Books.Count>0&&demo.Natural>0,"sample has complete lives and natural skills");
    Check(demo.People.Any(p=>p.Star)&&demo.Duels.Count>0,"sample includes living favorites and recent battles");
    var living=demo.People.Where(p=>!p.Child).ToList();
    var crafted=living.SelectMany(p=>p.Bag.AttireItems??[]).Where(i=>i.Source==WearSource.Crafted).ToList();
    Console.WriteLine($"Sample favorites={demo.People.Count(p=>p.Star)} biographies={demo.Books.Count} recent outcomes={demo.Duels.Count} disabilities={living.Count(p=>p.DisabledByWound)}");
    Console.WriteLine("Living adults by first trade: "+string.Join(", ",living.GroupBy(p=>p.Shop.Entry).Select(g=>g.Key+" "+g.Count())));
    Console.WriteLine($"Among {living.Count} living adults: {living.Sum(p=>p.Shop.WorkTurns)} shifts, {living.Sum(p=>p.Shop.MissedPractice)} instead of meditation, {crafted.Count} crafted items held, {crafted.Count(i=>i.Equipped)} worn; {living.Count(p=>p.Shop.Forge.Batch!=null||p.Shop.Scribe.Batch!=null)} with unfinished work");
    foreach(var artisan in living.Where(p=>p.Shop.Entry is CraftEntry.Teacher or CraftEntry.Meeting or CraftEntry.Drawing&&p.Shop.Forge.Batch!=null).Take(4))
        Console.WriteLine($"Example: {artisan.Name} {demo.TradeOrigin(artisan)} {artisan.Shop.Forge.Batch!.Name}");
    File.WriteAllBytes(demoFile,data);
    Console.WriteLine($"450y wilderness: {demo.Mines.Count} mines, {demo.Mines.Values.Count(v=>v.Flags.Count>0)} flagged, {demo.Caves.Count} homes, {demo.Sects.Count} sects, {demo.Funds.Count} funds, {demo.Fairs.Count(f=>f.Open)} fairs, {demo.People.Count(p=>p.Settled)} settled");
    Console.WriteLine($"Sample: {demo.People.Count} living, {demo.Books.Count} books, {demo.Natural} natural laws, {demo.People.Count(x=>x.Star)} living favorites, {demo.Spars} spars, {demo.Raids} raids, {demo.Feuds} feuds, {demo.Assaults} assaults, {demo.WarDuels} wartime clashes, {demo.DuelDeaths} deaths in duels, {demo.LongDuels} multi-strike encounters, {demo.Chases} chases, {demo.Escapes} escapes");
    Console.WriteLine($"Settled fights: {demo.DuelRounds} strikes, {demo.DuelRounds-demo.Misses} contacts, {demo.Misses} misses, {demo.Dodges} dodges");
    var replaySample=Storage.Decode(data,settings);
    demo.Advance(Year);replaySample.Advance(Year);
    Check(Storage.Hash(demo)==Storage.Hash(replaySample),"sample deterministic continuation 600");
    File.WriteAllText(Path.Combine(output,"sample-book.txt"),demo.Books[0].Story);return;
}
if(argsMap.ContainsKey("--sim-test")){
    var initial=argsMap.TryGetValue("--config",out var config)?Storage.ReadPreset(config,settings):settings.Default;
    var w=Scenario(Option("seed",418),Option("population",300),initial);
    var writer=new List<string>{"year,population,deaths,laws,ruins,biographies,elapsed_ms,marriages,births,minors,waiting,adults_born_here,generation,qi,foundation,core,soul,spirit"};
    var generations=new Dictionary<int,int>();
    var retreating=new HashSet<int>();var near=new Dictionary<int,double>();
    int afflicted=0,severe=0,malice=0,targetedMalice=0;
    long last=0;
    int generation=1,prior=w.Seq;
    var sw=Stopwatch.StartNew();
    for(int i=1;i<=Option("years",150);i++){
        w.Advance(Year);
        for(int id=prior+1;id<=w.Seq;id++){
            if(!w.Families.TryGetValue(id,out var k)||k.Father==0)continue;
            int g=1+Math.Max(generations.GetValueOrDefault(k.Mother,1),generations.GetValueOrDefault(k.Father,1));
            generations.Add(id,g);generation=Math.Max(generation,g);
        }
        prior=w.Seq;
        var ranks=new int[5];int minors=0,waiting=0,grown=0;
        foreach(var p in w.People){
            if(p.Rank==2){
                near[p.Id]=Math.Max(near.GetValueOrDefault(p.Id),p.Xp/w.Need(p));
                if(p.Act==Work.Retreat)retreating.Add(p.Id);
            }
            if(p.Demon>0)afflicted++;
            if(p.Demon>=7)severe++;
            for(int z=p.History.Count-1;z>=0&&p.History[z].Id>last;z--){
                var h=p.History[z];if(h.Type==Deed.Malice){malice++;if(h.Other>0)targetedMalice++;}
            }
            ranks[p.Rank]++;
            if(p.Child){minors++;if(p.Guardian==0)waiting++;}
            else if(p.Family?.Father>0)grown++;
        }
        last=w.Serial;
        if(w.People.Count+w.Past.Count!=w.Seq||w.People.Count>w.I("population"))throw new Exception("population accounting");
        writer.Add($"{i},{w.People.Count},{w.Past.Count},{w.Laws.Count},{w.Laws.Count(l=>l.Shrine>=0)},{w.Books.Count},{sw.ElapsedMilliseconds},{w.Families.Values.Count(k=>k.Mate>0)/2},{generations.Count},{minors},{waiting},{grown},{generation},"+string.Join(",",ranks));
    }
    File.WriteAllLines(Path.Combine(output,"years.csv"),writer);
    var json=JsonSerializer.Serialize(new{w.Seed,w.Tick,maps=w.Maps.Length,crossings=w.Crossings.Count,population=w.People.Count,dead=w.Past.Count,laws=w.Natural,marriages=w.Families.Values.Count(k=>k.Mate>0)/2,births=generations.Count,generation,w.Visitors,w.Sold,
        w.Spars,w.Raids,w.Feuds,w.Assaults,w.WarDuels,w.DuelDeaths,strikes=w.DuelRounds,contacts=w.DuelRounds-w.Misses,w.Misses,w.Dodges,multiStrike=w.LongDuels,w.Chases,w.Escapes,
        estates=w.People.Sum(p=>p.History.Count(h=>h.Type==Deed.Inherit)),evidence=w.People.Count(p=>p.Testimony>0),afflicted,severe,malice,targetedMalice,core=near.Count,half=near.Values.Count(v=>v>=.5),ready=near.Values.Count(v=>v>=1),retreats=retreating.Count,soul=w.People.Count(p=>p.Rank>=3)+w.Past.Values.Count(p=>p.Rank>=3),demon=w.People.Count(p=>p.Demon>0),hash=Storage.Hash(w),elapsed=sw.ElapsedMilliseconds});
    File.WriteAllText(Path.Combine(output,"simulation.json"),json);Console.WriteLine(json);return;
}
if(argsMap.ContainsKey("--lineage-observe")){
    LineageObservation.Run(Scenario(Option("seed",418),Option("population",300)),settings,Option("years",1000),Option("start",140),output);
    return;
}
if(argsMap.ContainsKey("--origins-observe")){
    var w=Scenario(Option("seed",418),Option("population",300));
    w.Advance(Option("start",95)*Year);
    var bytes=Storage.Encode(w);File.WriteAllBytes(Path.Combine(output,"before.wxs"),bytes);
    var replay=Storage.Decode(bytes,settings);
    long start=w.Tick;int visitors=w.Visitors;long sold=w.Sold;
    var shots=new List<string>();long prior=-100;var seen=new HashSet<string>();
    for(int step=1;step<=10*Year;step++){
        w.Advance(1);
        if(step-prior<90||step>10*Year-50)continue;
        foreach(var p in w.People){
            if(p.End<=w.Tick+60||p.History.Count==0)continue;
            var h=p.History[^1];if(h.Tick!=w.Tick)continue;
            string kind=h.Type switch{
                Deed.Start=>"arrival",Deed.Purchase=>"pills",Deed.Win=>"breakthrough",
                Deed.Malice=>h.Other==0?"thought":"assault",Deed.Injured when h.Other!=0=>"injury",
                Deed.Obsession when p.Demon>0=>"haunted",_=>""
            };
            if(kind==""||!seen.Add(kind))continue;
            var node=kind switch{"haunted" or "thought" or "assault"=>Work.Malice,"pills"=>Work.Retreat,_=>Work.Rest};
            shots.Add($"{step}\t{p.Id}\t{node}\t0\t{kind}\t{h.Text}");
            prior=step;break;
        }
    }
    File.WriteAllLines(Path.Combine(output,"camera.tsv"),shots);
    replay.Advance(w.Tick-start);
    Check(Storage.Hash(replay)==Storage.Hash(w)&&Storage.Hash(w)==Storage.Hash(Storage.Decode(Storage.Encode(w),settings)),"ten-year natural replay with arrivals, pills and malice");
    Console.WriteLine($"end={w.People.Count} migrated={w.Visitors-visitors} sold={w.Sold-sold} shots={seen.Count} hash={Storage.Hash(w)}");
    return;
}
if(argsMap.ContainsKey("--family-observe")){
    var w=Scenario(Option("seed",418),Option("population",300));w.Advance(Option("start",36)*Year);
    var bytes=Storage.Encode(w);File.WriteAllBytes(Path.Combine(output,"before.wxs"),bytes);
    var replay=Storage.Decode(bytes,settings);int initial=w.People.Count,seq=w.Seq,outsiders=w.Visitors;
    long start=w.Tick;w.Advance(10*Year);replay.Advance(10*Year);
    var events=w.People.SelectMany(p=>p.History.Where(h=>h.Tick>start&&h.Type is Deed.Marriage or Deed.Birth or Deed.Child or Deed.Proposal or Deed.ComingOfAge or Deed.Tutor or Deed.Ward)
        .Select(h=>(p,h))).OrderBy(x=>x.h.Tick).ThenBy(x=>x.h.Id).ToArray();
    File.WriteAllLines(Path.Combine(output,"family.tsv"),events.Select(x=>$"{x.h.Tick-start}\t{x.p.Id}\t{x.p.Name}\t{x.h.Type}\t{x.h.Text}"));
    var shots=new List<string>();long last=-100;
    var seen=new HashSet<Deed>();
    foreach(var (p,h) in events){
        long when=h.Tick-start;
        if(when<last+60||when>=10*Year-40||seen.Contains(h.Type)||h.Type==Deed.Ward)continue;
        var (node,tab)=h.Type switch{
            Deed.Marriage=>(Work.Court,0),Deed.Child=>(Work.Raise,0),Deed.Birth=>(Work.Rest,6),
            Deed.Tutor=>(Work.Rest,0),_=>(Work.Rest,1)
        };
        shots.Add($"{when}\t{p.Id}\t{node}\t{tab}");
        seen.Add(h.Type);last=when;
    }
    File.WriteAllLines(Path.Combine(output,"camera.tsv"),shots);
    Check(Storage.Hash(replay)==Storage.Hash(w)&&Storage.Hash(w)==Storage.Hash(Storage.Decode(Storage.Encode(w),settings)),"ten-year natural replay from active family save");
    Console.WriteLine($"start={initial} end={w.People.Count} births={w.Seq-seq-w.Visitors+outsiders} visitors={w.Visitors-outsiders} marriages={w.Families.Values.Count(k=>k.Married>start)/2} grown={events.Count(x=>x.h.Type==Deed.ComingOfAge)} hash={Storage.Hash(w)}");
    return;
}
if(argsMap.ContainsKey("--market-scale")){MarketScaleTests.Run(settings,Check);return;}
if(argsMap.ContainsKey("--duel-sample")){
    var demo=Storage.Decode(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Sample.wxs")),settings);
    var fallen=demo.Past.Values.Where(p=>p.Killer!=0).OrderBy(p=>p.Tick).ToArray();
    var victims=fallen.Select(p=>p.Id).ToHashSet();
    var students=demo.People.Where(p=>victims.Contains(p.Teacher)).ToList();
    Check(fallen.LongLength==demo.DuelDeaths,"sample death count against permanent identities");
    var report=new{demo.Seed,demo.Tick,demo.Spars,demo.Raids,demo.Feuds,demo.Assaults,demo.WarDuels,demo.DuelDeaths,multiStrike=demo.LongDuels,strikes=demo.DuelRounds,
        contacts=demo.DuelRounds-demo.Misses,demo.Misses,demo.Dodges,demo.Chases,demo.Escapes,active=demo.ActiveDuels.Count,
        recent=demo.Duels.Select(d=>new{d.Started,d.Tick,d.Title,d.Challenger,d.Opponent,d.Result,d.Winner,d.Fallen}),
        studentsNow=students.Count,livingWithEvidence=students.Count(p=>p.Testimony!=0),
        students=students.Select(p=>new{p.Id,p.Name,p.Teacher,p.Testimony,
            killerAlive=demo.Get(demo.Past[p.Teacher].Killer)!=null,
            facts=p.History.Where(h=>h.Type==Deed.Evidence||
                h.Other==demo.Past[p.Teacher].Killer&&h.Type is Deed.Redress or Deed.Peace or Deed.Duel)
                .Select(h=>new{h.Tick,h.Text})}),
        heirsNow=demo.People.Count(p=>p.History.Any(e=>e.Type==Deed.Inherit)),
        disabledNow=demo.People.Count(p=>p.DisabledByWound),
        victims=fallen.Select(v=>new{v.Name,v.Id,v.Tick,v.Killer,witnesses=v.Witnesses?.Length??0,
            pupils=students.Count(p=>p.Teacher==v.Id)+demo.Past.Values.Count(p=>p.Master==v.Id&&p.Tick>=v.Tick)})};
    var json=JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true});
    File.WriteAllText(Path.Combine(output,"sample.json"),json);Console.WriteLine(json);return;
}
if(argsMap.ContainsKey("--bows")){BowTests.Run(settings,Check,output);return;}
if(argsMap.ContainsKey("--bow-survey")){
    DuelSurvey.Bows(settings,Check,output,argsMap.ContainsKey("--far"),Option("firstseed",418),Option("seeds",100));return;
}
if(argsMap.ContainsKey("--weapon-survey")){DuelSurvey.Weapons(settings,Check,output);return;}
if(argsMap.ContainsKey("--duel-matrix")){
    DuelSurvey.Matrix(settings,Check,output,Option("body",0),Option("spread",-1),
        firstSeed:Option("firstseed",418),seeds:Option("seeds",100),freshTerrain:argsMap.ContainsKey("--fresh-terrain"));
    return;
}
if(argsMap.ContainsKey("--ga-profile")){
    SimulationProfile.Run(settings,output,Option("seed",418),Option("population",1000),Option("size",256),Option("ticks",600));
    return;
}
if(argsMap.ContainsKey("--duel-scale")){DuelSurvey.Scale(settings,Check);return;}
if(argsMap.ContainsKey("--trinity")){
    TrinityTests.Run(settings,Check,output);
    Console.WriteLine($"{count} trinity checks passed");return;
}
if(argsMap.ContainsKey("--gear-matrix")){
    new GearMatrixTests(settings,output).Run(Option("groups",12));return;
}
if(argsMap.ContainsKey("--gear-care")){
    World.CheckGearCare(settings,Check,output);
    ArmoryTests.Run(settings,Check,output);
    Console.WriteLine($"{count} gear care checks passed");return;
}
if(argsMap.ContainsKey("--armory")){
    ArmoryTests.Run(settings,Check,output);
    ArmoryTests.SampleAndScale(settings,Check);
    Console.WriteLine($"{count} armory checks passed");return;
}
if(argsMap.ContainsKey("--world-history")){
    WorldHistoryTests.Run(settings,Check);
    Console.WriteLine($"{count} world history checks passed");return;
}
if(argsMap.ContainsKey("--interventions")){
    InterventionTests.Run(settings,Check);
    Console.WriteLine($"{count} intervention checks passed");return;
}
if(argsMap.ContainsKey("--duels")){
    DuelTests.Run(settings,Check);
    Console.WriteLine($"{count} duel checks passed");return;
}
if(argsMap.ContainsKey("--fight-packs")){World.CheckFightPacks(settings,Check);Console.WriteLine($"{count} fight pack checks passed");return;}
if(argsMap.ContainsKey("--wolf-collision")){World.CheckWolfCollision(settings,Check);Console.WriteLine($"{count} wolf collision checks passed");return;}
if(argsMap.ContainsKey("--broker")){
    BrokerTests.Run(settings,Check);
    Console.WriteLine($"{count} broker checks passed");return;
}
if(argsMap.ContainsKey("--cave-market")){
    CaveMarketTests.Run(settings,Check);
    Console.WriteLine($"{count} cave exchange checks passed");return;
}
if(argsMap.ContainsKey("--pouch")){
    PouchTests.Run(settings,Check);
    Console.WriteLine($"{count} pouch checks passed");return;
}
if(argsMap.ContainsKey("--personal")){
    PersonalTradeTests.Run(settings,Check);
    Console.WriteLine($"{count} personal checks passed");return;
}
if(argsMap.ContainsKey("--compound")){
    CompoundTests.Run(settings,Check);
    Console.WriteLine($"{count} compound checks passed");return;
}
if(argsMap.ContainsKey("--wardrobe")){
    WardrobeTests.Run(settings,Check);
    Console.WriteLine($"{count} wardrobe checks passed");return;
}
if(argsMap.ContainsKey("--schools")){
    SchoolTests.Run(settings,Check);
    Console.WriteLine($"{count} school checks passed");return;
}
if(argsMap.ContainsKey("--workshop")){
    WorkshopTests.Run(settings,Check);
    Console.WriteLine($"{count} workshop checks passed");return;
}
if(argsMap.ContainsKey("--craft")){
    CraftWorkTests.Run(settings,Check);
    Console.WriteLine($"{count} craft checks passed");return;
}
if(argsMap.ContainsKey("--origins")||!new[]{"--atlas","--family","--friction","--lineage","--scale","--burst","--walking"}.Any(argsMap.ContainsKey)){
    ProgressionTests.Run(settings,Check);
    TreasuryTests.Run(settings,Check);
    WardrobeTests.Run(settings,Check);
    PersonalTradeTests.Run(settings,Check);
    PouchTests.Run(settings,Check);
    BrokerTests.Run(settings,Check);
    CompoundTests.Run(settings,Check);
    if(!argsMap.ContainsKey("--origins"))WorkshopTests.Run(settings,Check);
    if(!argsMap.ContainsKey("--origins"))CraftWorkTests.Run(settings,Check);
    OriginTests.Run(settings,Check);
    if(!argsMap.ContainsKey("--origins"))DuelTests.Run(settings,Check);
    if(!argsMap.ContainsKey("--origins"))InterventionTests.Run(settings,Check);
    if(!argsMap.ContainsKey("--origins"))TrinityTests.Run(settings,Check,output);
    if(!argsMap.ContainsKey("--origins"))ArmoryTests.Run(settings,Check,output);
    if(argsMap.ContainsKey("--origins")){Console.WriteLine($"{count} origin checks passed");return;}
}
// Closed-world fixtures require a fixed cast and no automatic purchases.
var standard=settings;
settings=new Rules(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"rules.json")));
settings.Default["visitors"]=settings.Default["shopChance"]=settings.Default["sectChance"]=0;
settings.Default["pillPrice"]=1000000;
if(argsMap.ContainsKey("--mind-check")){
    MindTests.Run(settings,Check,output);Console.WriteLine($"{count} mind checks passed");return;
}
if(argsMap.ContainsKey("--atlas")){
    AtlasTests.Run(settings,Check);FlightTests.Run(settings,Check);BrushTests.Run(settings,Check);
    Console.WriteLine($"{count} atlas checks passed");return;
}
if(argsMap.ContainsKey("--walking")){
    FootingTests.Run(settings,Check);
    MotionTests.Run(settings,Check);FlightTests.Run(settings,Check);HeartTests.Run(settings,Check,output);
    WorldCollisionTests.Run(standard,Check,output);
    Console.WriteLine($"{count} walking checks passed");return;
}
if(argsMap.ContainsKey("--family")){
    FamilyTests.Run(settings,Check,output);
    World.CheckReunions(settings,Check);
    Console.WriteLine($"{count} family checks passed");return;
}
if(argsMap.ContainsKey("--friction")){
    InvitationTests.Run(settings,Check);JointTests.Run(settings,Check);
    DisputeTests.Run(settings,Check,output);FrictionTests.Run(settings,Check);
    Console.WriteLine($"{count} social checks passed");return;
}
if(argsMap.ContainsKey("--burst")){
    BurstTest.Run(settings,output,Option("repeats",12));
    AtlasTests.CheckWaveSave(settings,Check);
    return;
}
if(argsMap.ContainsKey("--scale")){AtlasTests.Scale(settings,output);return;}
SchoolTests.Run(settings,Check);
LineageTests.Run(settings,Check,output);
if(argsMap.ContainsKey("--lineage")){Console.WriteLine($"{count} lineage checks passed");return;}
CheckFriendships(settings,Check,output);
FamilyTests.Run(settings,Check,output);
AtlasTests.Run(settings,Check);
GeographyTests.Run(settings,Check);
BrushTests.Run(settings,Check);
FootingTests.Run(settings,Check);
MotionTests.Run(settings,Check);
HeartTests.Run(settings,Check,output);
MindTests.Run(settings,Check,output);
FlightTests.Run(settings,Check);
settings=standard;
TestOutings();
MomentTests.Run(settings,Check);
CheckLifeTen(settings,Check);
CheckDisposition(settings,Check,output);
CheckNatures(settings,Check,output);
ThoughtTests.Run(settings,Check);
SettlementTests.Run(settings,Check,output);
MineTrafficTests.Run(settings,Check);
CheckDynasty();
CheckControl();
StorageTests.Run(settings,Check,output);
var first=Fresh(300);
Check(first.People.Count==300&&first.Natural==0&&first.Laws.Count==0&&first.People.Select(p=>p.Name).Distinct().Count()==300,"300 unique adult cultivators, no preexisting arts");
var startHash=Storage.Hash(first);first.Advance(0);Check(Storage.Hash(first)==startHash,"pause");
var original=Storage.Encode(first);
var copy=Storage.Decode(original,settings);
Check(Storage.Hash(copy)==startHash,"save round trip preserves world");
var bad=original.ToArray();bad[^4]^=33;
try{Storage.Decode(bad,settings);throw new Exception();}catch(InvalidDataException){Check(true,"corruption detected");}
foreach(int speed in new[]{1,2,3,4,5}){
 var sim=Storage.Decode(original,settings);for(int i=0;i<600/speed;i++)sim.Advance(speed);
 Check(sim.Tick==600&&sim.People.Where(x=>x.Id<=300).All(x=>x.Age(sim.Tick)==sim.I("adult")+1),"one year at speed "+speed);
 if(speed==1)first=sim;else Check(Storage.Hash(sim)==Storage.Hash(first),"speed does not alter results");
}
first.Advance(14027);copy=Storage.Decode(Storage.Encode(first),settings);
first.Advance(17500);copy.Advance(17500);Check(Storage.Hash(first)==Storage.Hash(copy),"continued seeded simulation after reload");
var invalid=new Dictionary<string,double>(first.Config){["annual"]=120,["third"]=90};
var backup=Storage.Hash(first);
try{first.Apply(settings,invalid);throw new Exception();}catch(InvalidDataException){Check(Storage.Hash(first)==backup,"invalid batch rejected in full");}
long oldEnd=first.People[0].End;
first.Apply(settings,new(first.Config){["life0"]=21,["annual"]=135});
Check(first.People[0].End==oldEnd&&Storage.Decode(Storage.Encode(first),settings).C("annual")==135,"life change nonretroactive and config saved");
var a=Fresh(0);var x=a.SpawnOnLand();var y=a.SpawnOnLand();
Check(a.SeedHistoricalArt(x)&&a.Apprentice(x,y,true)&&a.BeginLesson(x,y,0),"start lesson");
var before=Storage.Decode(Storage.Encode(a),settings);before.Die(before.Get(x.Id)!,"寿元已尽");
Check(before.Laws.Single().Shrine==x.Site&&before.Get(y.Id)!.Arts.Count==0&&before.Books.Count==0,"incomplete transmission leaves ruin, no unstarred book");
a.Advance(a.I("lesson")*Month);
Check(y.Arts.Count==1&&a.Laws.Single().Holders==2,"exactly one completed transmission");
Check(x.Origin==Origin.Heaven&&y.Origin==Origin.Heaven&&
    x.History.Any(h=>h.Type==Deed.Pass&&h.Other==y.Id&&h.Tag==FactTag.Lesson)&&
    y.History.Any(h=>h.Type==Deed.Learn&&h.Other==x.Id&&h.Tag==FactTag.Lesson),
    "the actual teacher and pupil record opposite roles without changing their origins");
a.Star(x);a.Die(x,"伤重");a.Die(x,"伤重");
Check(a.Books.Count==1&&a.Laws.Single().Holders==1&&a.Laws.Single().Shrine<0&&y.History.Count(v=>v.Type==Deed.Grief)==1,"one death, one report, no duplicate treasure");
var bio=a.Books.Single().Story;File.WriteAllText(Path.Combine(output,"biography.txt"),bio);
Check(Storage.Decode(Storage.Encode(a),settings).Books.Single().Story==bio,"preserved original biography");
Check(x.History.Count==0&&a.Books.Single().Id==x.Id&&bio.Contains("伤重，卒于"),"only text and the identity key remain after death");
a.Promote(y,true);a.Promote(y,true);a.Promote(y,true);Check(y.Star&&y.Auto&&a.Books.Count==1,"auto-star at Yuan Ying without book");
a.Star(y);a.Die(y,"寿元已尽");Check(a.Books.Count==1&&a.Laws[0].Shrine==y.Site,"manual removal before death");
var l=Fresh(0);var learner=l.SpawnOnLand();for(int i=0;i<3;i++){l.SeedHistoricalArt(learner);l.Laws[i].Kind=0;l.Laws[i].Power=20;}
Check(Math.Abs(l.Bonus(learner,0)-.275)<.00001,"same bonus attenuation");
l.Laws[2].Kind=1;Check(l.Bonus(learner,0)==.25&&l.Bonus(learner,1)==.1,"different stats independent");
var t=Fresh(0);var traveler=t.SpawnOnLand();t.Send(traveler,12,true);var duration=traveler.Until;t.Advance(duration/2);
var t2=Storage.Decode(Storage.Encode(t),settings);t.Advance(500);t2.Advance(500);Check(Storage.Hash(t)==Storage.Hash(t2)&&traveler.Trips>0,"travel resume");
var u=Fresh(0);var muted=u.SpawnOnLand();u.Star(muted);Check(u.Books.Count==0,"alive favorite no book");
var low=Fresh(0);var norm=low.SpawnOnLand();var high=Storage.Decode(Storage.Encode(low),settings);high.Apply(settings,new(high.Config){["move0"]=200});
low.Send(norm,12,false);high.Send(high.People.Single(),12,false);
Check(Math.Abs(norm.Until-2*high.People.Single().Until)<=1,"realm movement coefficient");
var oneRoot=Fresh(0);
oneRoot.Apply(settings,new(oneRoot.Config){["root1"]=1000,["root2"]=0,["root3"]=0,["root4"]=0,["root5"]=0});
Check(Enumerable.Range(0,30).All(n=>System.Numerics.BitOperations.PopCount((uint)oneRoot.SpawnOnLand(n%10).Roots)==1),"configured spirit roots applied");
foreach(var edit in new[]{("root5",1),("life0",16),("earthArt",100)}){
 var state=Storage.Hash(first);try{first.Apply(settings,new(first.Config){[edit.Item1]=edit.Item2});throw new Exception();}catch(InvalidDataException){Check(Storage.Hash(first)==state,"reject invalid "+edit.Item1);}
}
var barrier=Fresh(0);var master=barrier.SpawnOnLand();var pupil=barrier.SpawnOnLand();barrier.SeedHistoricalArt(master);barrier.Apprentice(master,pupil,true);
barrier.Laws[0].Need=1;Check(!barrier.BeginLesson(master,pupil,0),"rank required before learning");
barrier.Promote(pupil,true);Check(barrier.BeginLesson(master,pupil,0),"rank requirement met");
var preset=Path.Combine(output,"preset.json");
Storage.WritePreset(preset,oneRoot.Config);
var configured=new World(418,300,settings,Storage.ReadPreset(preset,settings));
Check(configured.People.All(p=>System.Numerics.BitOperations.PopCount((uint)p.Roots)==1),"preset before world creation");
var older=Fresh(5);var archive=Path.Combine(output,"test-save.wxs");
Storage.Replace(archive,Storage.Encode(older));string beforeHash=Storage.Hash(older);
older.Advance(800);Storage.Replace(archive,Storage.Encode(older));
Check(Storage.Hash(Storage.Decode(File.ReadAllBytes(archive+".bak"),settings))==beforeHash,"backup stores prior world");
var corrupt=File.ReadAllBytes(archive);corrupt[^8]^=32;
try{Storage.Decode(corrupt,settings);throw new Exception();}catch(InvalidDataException){Check(true,"corrupted data refused");}
var reports=new List<string>{"seed,years,initial,alive,deaths,natural_laws,ruins,survivor_journeys,survivor_disciples,stories,elapsed_ms"};
int arts=0;int seeds=Option("runs",30);var watch=Stopwatch.StartNew();
for(int n=0;n<seeds;n++){
    var sw=Stopwatch.StartNew();
    var world=Scenario(Option("startseed",418)+n,300);
    world.Star(world.People[0]);world.Advance(150*Year);
    arts+=world.Natural;
    if(world.People.Count+world.Past.Count!=world.Seq||world.Seq!=300+world.Visitors+world.Rebirths+world.Families.Values.Count(k=>k.Father>0)||world.Laws.Any(f=>f.Holders!=world.People.Count(p=>p.Arts.Contains(f.Id)||p.SealedArts?.Contains(f.Id)==true)))throw new Exception("bad invariant");
    reports.Add($"{world.Seed},150,300,{world.People.Count},{world.Past.Count},{world.Natural},{world.Laws.Count(f=>f.Shrine>=0)},{world.People.Sum(x=>x.Trips)},{world.People.Count(x=>x.Teacher>0)},{world.Books.Count},{sw.ElapsedMilliseconds}");
}
Console.WriteLine($"{count} assertions, {seeds} seeds, {arts} new laws, mean {arts/(double)seeds:F3}, run {watch.ElapsedMilliseconds}ms");
File.WriteAllLines(Path.Combine(output,"seeds.csv"),reports);
