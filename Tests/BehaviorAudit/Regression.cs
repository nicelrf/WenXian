namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        sealed class Violation(string message):Exception(message);
        // This one suite logs its own assertions and raises an exception at the
        // first violation. Forward those actual checks to the same index.
        static void CheckSuccession(Rules rules,Action<bool,string> check){
            using var log=new StringWriter();
            var previous=Console.Out;
            string? failed=null;
            try{Console.SetOut(log);SuccessionTests.Run(rules);}
            catch(Exception e) when(e.Message.StartsWith("M5 succession: ")){failed=e.Message;}
            finally{Console.SetOut(previous);}
            foreach(var text in log.ToString().Split('\n'))
                if(text.StartsWith("PASS   succession · "))check(true,text.TrimEnd());
            if(failed!=null)check(false,failed);
        }
        // Execute the existing mechanical checks separately from the decision
        // audit. Keep the full assertion text even for suites that stop early.
        void Regression(){
            var groups=options.GetValueOrDefault("--group","").Split(',');
            if(options.ContainsKey("--group"))foreach(string id in groups)
                Require(int.TryParse(id,out int g)&&g>=1&&g<=26&&g.ToString("D2")==id,"--group 需要两位编号 01 到 26，可用逗号分隔");
            void RunSuite(string group,string suite,Action<Rules,Action<bool,string>,string> run){
                if(options.ContainsKey("--group")&&!groups.Contains(group))return;
                RunCase(group+"."+suite,suite,()=>{
                    string relative=Path.Combine("checks",group,suite),folder=Path.Combine(output,relative);
                    Directory.CreateDirectory(folder);
                    using var writer=new StreamWriter(Path.Combine(folder,"checks.log"));
                    int assertions=0;
                    void Check(bool correct,string label){
                        writer.WriteLine((correct?"PASS  ":"FAIL  ")+label);
                        assertions++;
                        if(!correct)throw new Violation(label);
                    }
                    try{
                        run(new Rules(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"rules.json"))),Check,folder);
                        Require(assertions>0,"未执行有效断言");
                        Conclude(Passed,assertions+" 条机制断言。仅覆盖本组检查的前提和结果。");
                    }catch(Violation e){Conclude(Error,e.Message);}
                    finally{Record(new{assertions,relative});}
                });
            }
            // 01 入世、成年与监护
            RunSuite("01","Names",(r,c,folder)=>World.CheckNames(r,c,0));
            RunSuite("01","Origin",(r,c,folder)=>OriginTests.Run(r,c));
            RunSuite("01","Population",(r,c,folder)=>PopulationTests.Run(r,c));
            // 02 志向、人格、心性、记忆与压力
            RunSuite("02","Heart",(r,c,folder)=>HeartTests.Run(r,c,folder));
            RunSuite("02","Aspiration",(r,c,folder)=>World.CheckAspirations(r,c));
            RunSuite("02","Nature",(r,c,folder)=>World.CheckNatures(r,c,folder));
            RunSuite("02","DecisionSnapshot",(r,c,folder)=>World.CheckDecisionSnapshots(r,c));
            RunSuite("02","Mind",(r,c,folder)=>MindTests.Run(r,c,folder));
            RunSuite("02","Behavior",(r,c,folder)=>World.CheckBehavior(r,c,folder));
            RunSuite("02","LifeTen",(r,c,folder)=>World.CheckLifeTen(r,c));
            // 03 静修、突破、恢复与双修
            RunSuite("03","Progression",(r,c,folder)=>ProgressionTests.Run(r,c));
            RunSuite("03","PillFate",(r,c,folder)=>PillFateTests.Run(r,c));
            RunSuite("03","Feedback",(r,c,folder)=>FeedbackTests.Run(r,c));
            // 04 寻徒、授业、功法与秘籍
            RunSuite("04","Joint",(r,c,folder)=>JointTests.Run(r,c));
            RunSuite("04","School",(r,c,folder)=>SchoolTests.Run(r,c));
            RunSuite("04","SecretBook",(r,c,folder)=>World.TestBooks(r,c,folder));
            RunSuite("04","FixedArt",(r,c,folder)=>World.CheckFixedArts(r,c));
            RunSuite("04","Specials",(r,c,folder)=>World.CheckSpecials(r,c));
            // 05 归舍、洞府、借住与继承
            RunSuite("05","LivelihoodRoutes",(r,c,folder)=>World.CheckLivelihoodRoutes(r,c));
            RunSuite("05","PlacementGround",(r,c,folder)=>World.CheckPlacementGround(r,c));
            RunSuite("05","Settlement",(r,c,folder)=>SettlementTests.Run(r,c,folder));
            RunSuite("05","CaveMarket",(r,c,folder)=>CaveMarketTests.Run(r,c));
            RunSuite("05","Livelihood",(r,c,folder)=>World.CheckLivelihood(r,c));
            // 06 矿讯、矿班、驻守、争矿与送库
            RunSuite("06","GeographyValleys",(r,c,folder)=>GeographyTests.Valleys(r,c));
            RunSuite("06","OreKnowledge",(r,c,folder)=>World.CheckOreKnowledge(r,c));
            RunSuite("06","MineTraffic",(r,c,folder)=>MineTrafficTests.Run(r,c));
            RunSuite("06","FoothillSurvey",(r,c,folder)=>World.CheckFoothillSurvey(r,c));
            RunSuite("06","OreField",(r,c,folder)=>World.CheckOreFields(r,c,folder));
            RunSuite("06","MineValley",(r,c,folder)=>World.CheckMineValleys(r,c,0));
            // 07 出游、寻路、返乡与跨界
            RunSuite("07","Geography",(r,c,folder)=>GeographyTests.Run(r,c));
            RunSuite("07","Brush",(r,c,folder)=>BrushTests.Run(r,c));
            RunSuite("07","Motion",(r,c,folder)=>MotionTests.Run(r,c));
            RunSuite("07","WaveSave",(r,c,folder)=>AtlasTests.CheckWaveSave(r,c));
            RunSuite("07","RealmFlight",(r,c,folder)=>World.CheckRealmFlight(r,c));
            RunSuite("07","FlightRecovery",(r,c,folder)=>World.CheckFlightRecovery(r,c));
            RunSuite("07","Footing",(r,c,folder)=>FootingTests.Run(r,c));
            RunSuite("07","BorderFlight",(r,c,folder)=>World.CheckBorderFlight(r,c));
            RunSuite("07","Flight",(r,c,folder)=>FlightTests.Run(r,c));
            RunSuite("07","Atlas",(r,c,folder)=>AtlasTests.Run(r,c));
            // 08 让行、排队、水险与救援
            RunSuite("08","Shoreline",(r,c,folder)=>World.TestShoreline(r,c,8));
            RunSuite("08","WorldCollision",(r,c,folder)=>WorldCollisionTests.Run(r,c,folder));
            RunSuite("08","IdleLife",(r,c,folder)=>World.CheckIdleLife(r,c));
            RunSuite("08","Passage",(r,c,folder)=>World.CheckPassages(r,c));
            RunSuite("08","Narrow",(r,c,folder)=>NarrowTests.Regression(r,c));
            RunSuite("08","TwoWay",(r,c,folder)=>TwoWayTests.Regression(r,c));
            RunSuite("08","Traffic",(r,c,folder)=>TrafficTests.Run(r,c,folder));
            // 09 寻药、取材与宗门交货
            RunSuite("09","ForestGrowth",(r,c,folder)=>World.CheckForestGrowth(r,c,folder));
            RunSuite("09","HerbJourney",(r,c,folder)=>World.CheckHerbJourney(r,c));
            RunSuite("09","Produce",(r,c,folder)=>World.CheckProduceResources(r,c));
            RunSuite("09","Logging",(r,c,folder)=>LoggingTests.Run(r,c));
            RunSuite("09","CourtGathering",(r,c,folder)=>World.CheckCourtGathering(r,c));
            // 10 炼丹、炼器、制符、研图与订单
            RunSuite("10","Medicine",(r,c,folder)=>World.CheckMedicine(r,c,folder));
            RunSuite("10","CraftWork",(r,c,folder)=>CraftWorkTests.Run(r,c));
            RunSuite("10","Workshop",(r,c,folder)=>WorkshopTests.Run(r,c));
            RunSuite("10","CourtNature",(r,c,folder)=>World.CheckCourtNature(r,c,folder));
            // 11 装备、武器、修理与灵兽
            RunSuite("11","Relic",(r,c,folder)=>World.RelicChecks(r,c));
            RunSuite("11","GearCare",(r,c,folder)=>World.CheckGearCare(r,c,folder));
            RunSuite("11","Armory",(r,c,folder)=>ArmoryTests.Run(r,c,folder));
            RunSuite("11","Wardrobe",(r,c,folder)=>WardrobeTests.Run(r,c));
            RunSuite("11","FightPack",(r,c,folder)=>World.CheckFightPacks(r,c));
            RunSuite("11","Pouch",(r,c,folder)=>PouchTests.Run(r,c));
            RunSuite("11","Bow",(r,c,folder)=>BowTests.Run(r,c,folder));
            // 12 自留、寄售、交易与赠物
            RunSuite("12","Broker",(r,c,folder)=>BrokerTests.Run(r,c));
            RunSuite("12","Compound",(r,c,folder)=>CompoundTests.Run(r,c));
            RunSuite("12","MarketScale",(r,c,folder)=>MarketScaleTests.Run(r,c));
            RunSuite("12","Disposition",(r,c,folder)=>World.CheckDisposition(r,c,folder));
            RunSuite("12","DispositionField",(r,c,folder)=>World.CheckDispositionField(r,c));
            RunSuite("12","PersonalTrade",(r,c,folder)=>PersonalTradeTests.Run(r,c));
            RunSuite("12","WorldExchange",(r,c,folder)=>World.CheckWorldExchange(r,c));
            RunSuite("12","Treasury",(r,c,folder)=>TreasuryTests.Run(r,c));
            RunSuite("12","HeartTrade",(r,c,folder)=>World.CheckHeartTrade(r,c,folder));
            // 13 察觉、相识、传讯、访友与赴约
            RunSuite("13","CrowdSense",(r,c,folder)=>CrowdSenseTests.Run(r,c));
            RunSuite("13","SpatialIndexes",(r,c,folder)=>World.CheckSpatialIndexes(r,c));
            RunSuite("13","Knowledge",(r,c,folder)=>World.CheckKnowledge(r,c));
            RunSuite("13","Invitation",(r,c,folder)=>InvitationTests.Run(r,c));
            RunSuite("13","Reunion",(r,c,folder)=>World.CheckReunions(r,c));
            RunSuite("13","Greeting",(r,c,folder)=>World.CheckGreeting(r,c));
            RunSuite("13","SocialNature",(r,c,folder)=>World.CheckSocialNature(r,c,folder));
            // 14 道侣、家庭、血缘与育子
            RunSuite("14","Family",(r,c,folder)=>FamilyTests.Run(r,c,folder));
            RunSuite("14","Dynasty",(r,c,folder)=>DynastyTests.Run(r,c,folder));
            RunSuite("14","Lineage",(r,c,folder)=>LineageTests.Run(r,c,folder));
            // 15 邀约、会合、游山及各类同行
            RunSuite("15","Outing",(r,c,folder)=>World.CheckOutings(r,c));
            RunSuite("15","Ramble",(r,c,folder)=>World.CheckRambles(r,c));
            RunSuite("15","OutingSect",(r,c,folder)=>World.CheckOutingSect(r,c));
            RunSuite("15","OutingTreasure",(r,c,folder)=>OutingTreasureTests.Run(r,c));
            RunSuite("15","OutingGift",(r,c,folder)=>World.CheckOutingGifts(r,c));
            RunSuite("15","LeisureGround",(r,c,folder)=>World.CheckLeisureGround(r,c));
            // 16 分配、恩怨、报复、和解与遗愿
            RunSuite("16","Dispute",(r,c,folder)=>DisputeTests.Run(r,c,folder));
            RunSuite("16","Friendship",(r,c,folder)=>World.CheckFriendships(r,c,folder));
            // 17 切磋、劫掠、求援、退避与追逃
            RunSuite("17","Duel",(r,c,folder)=>DuelTests.Run(r,c));
            RunSuite("17","RaidLoot",(r,c,folder)=>World.CheckRaidLoot(r,c));
            RunSuite("17","RaidField",(r,c,folder)=>World.CheckRaids(r,c));
            RunSuite("17","Friction",(r,c,folder)=>FrictionTests.Run(r,c));
            // 18 三修战斗、攻防、伤势与脱战
            RunSuite("18","RealmHit",(r,c,folder)=>RealmHitTests.Run(r,c));
            RunSuite("18","SpellSeals",(r,c,folder)=>World.TestSpellSeals(r,c));
            RunSuite("18","RelicFights",(r,c,folder)=>World.RelicFights(r,c));
            RunSuite("18","CombatWeapon",(r,c,folder)=>CombatWeaponTests.Run(r,c));
            RunSuite("18","RangedSpacing",(r,c,folder)=>World.TestRangedSpacing(r,c));
            RunSuite("18","WolfCollision",(r,c,folder)=>World.CheckWolfCollision(r,c));
            RunSuite("18","CombatFlight",(r,c,folder)=>World.CheckCombatFlight(r,c));
            RunSuite("18","LiveFight",(r,c,folder)=>LiveFightTests.Run(r,c,folder));
            RunSuite("18","Trinity",(r,c,folder)=>TrinityTests.Run(r,c,folder));
            // 19 十万大山、界门、狩猎与还界
            RunSuite("19","MountainGate",(r,c,folder)=>World.CheckMountainGates(r,c));
            RunSuite("19","MountainWildlife",(r,c,folder)=>World.TestMountainWildlife(r,c));
            RunSuite("19","Wild",(r,c,folder)=>World.TestWilds(r,c,folder));
            RunSuite("19","MountainGoods",(r,c,folder)=>World.CheckMountainGoods(r,c));
            // 20 身故、讣闻、遗物与转生
            RunSuite("20","Fate",(r,c,folder)=>World.CheckFate(r,c));
            RunSuite("20","WorldHistory",(r,c,folder)=>WorldHistoryTests.Run(r,c));
            // 21 入退宗、募捐、筹建、继任与分宗
            RunSuite("21","Succession",(r,c,folder)=>CheckSuccession(r,c));
            RunSuite("21","Courts",(r,c,folder)=>World.CheckCourts(r,c,folder));
            RunSuite("21","SectFlag",(r,c,folder)=>SectFlagTests.Run(r,c,folder));
            RunSuite("21","Founding",(r,c,folder)=>World.CheckFounding(r,c));
            RunSuite("21","PublicFounding",(r,c,folder)=>World.CheckPublicFounding(r,c));
            RunSuite("21","CourtRights",(r,c,folder)=>CourtRightsTests.Run(r,c));
            // 22 差事、公库、营建、俸禄与阵法
            RunSuite("22","ArrayLife",(r,c,folder)=>World.CheckArrayLife(r,c,30));
            RunSuite("22","Construction",(r,c,folder)=>ConstructionTests.Run(r,c,3));
            RunSuite("22","ConstructionTerrain",(r,c,folder)=>ConstructionTerrainTests.Run(r,c));
            RunSuite("22","SectArray",(r,c,folder)=>World.CheckArrays(r,c,folder));
            RunSuite("22","TreasuryExchange",(r,c,folder)=>World.CheckTreasuryExchange(r,c));
            RunSuite("22","Patrol",(r,c,folder)=>World.TestPatrols(r,c));
            // 23 外交、盟誓、宣战、行军与停战
            RunSuite("23","SectGift",(r,c,folder)=>World.CheckSectGifts(r,c,folder));
            RunSuite("23","Diplomacy",(r,c,folder)=>World.CheckDiplomacy(r,c));
            RunSuite("23","League",(r,c,folder)=>LeagueTests.Run(r,c));
            RunSuite("23","MarchWar",(r,c,folder)=>MarchWarTests.Run(r,c,folder));
            RunSuite("23","RoutWar",(r,c,folder)=>RoutWarTests.Run(r,c,folder));
            RunSuite("23","FreeWar",(r,c,folder)=>FreeWarTests.Run(r,c,folder));
            RunSuite("23","HouseWar",(r,c,folder)=>HouseWarTests.Run(r,c,folder));
            // 24 大会选拔、接送、参赛、观战与返程
            RunSuite("24","Meet",(r,c,folder)=>MeetTests.Run(r,c));
            RunSuite("24","MeetTravel",(r,c,folder)=>World.CheckMeetTravel(r,c));
            RunSuite("24","MeetFight",(r,c,folder)=>MeetFightTests.Run(r,c));
            // 25 附身、交还控制、回应与天道干预
            RunSuite("25","FreeOrders",(r,c,folder)=>World.CheckFreeOrders(r,c));
            RunSuite("25","Possession",(r,c,folder)=>PossessionTests.Run(r,c));
            RunSuite("25","PossessionOrder",(r,c,folder)=>World.CheckPossessionOrders(r,c));
            RunSuite("25","Intervention",(r,c,folder)=>InterventionTests.Run(r,c));
            RunSuite("25","DivineEditor",(r,c,folder)=>DivineEditorTests.Run(r,c));
            RunSuite("25","PlayerBattle",(r,c,folder)=>PlayerBattleTests.Run(r,c));
            // 26 面板依据、脑图、心声、人生与存读
            RunSuite("26","LifeLedger",(r,c,folder)=>World.CheckLifeLedger(r,c,folder));
            RunSuite("26","Rules",(r,c,folder)=>RuleTests.Run(r,c,folder));
            RunSuite("26","Thought",(r,c,folder)=>ThoughtTests.Run(r,c));
            RunSuite("26","Narrative",(r,c,folder)=>World.CheckNarrative(r,c));
            RunSuite("26","Storage",(r,c,folder)=>StorageTests.Run(r,c,folder));
            RunSuite("26","Timeline",(r,c,folder)=>TimelineTests.Run(r,c));
            RunSuite("26","Moment",(r,c,folder)=>MomentTests.Run(r,c));
            RunSuite("26","LogicRepair",(r,c,folder)=>World.CheckLogicRepair(r,c,folder));
        }
    }
}
