namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using global::GameOasis.Shared.GameRecords;
using KifuwarabeGo2026.LobbyGui.Application;
using KifuwarabeGo2026.LobbyGui.MonoGame;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

internal static class LocalApplicationChecks
{
    public static void Run()
    {
        var directory=Path.Combine(Path.GetTempPath(),"Oasis app launch "+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        var assembly=Assembly.GetExecutingAssembly().Location;
        var manifestPath=Path.Combine(Path.GetDirectoryName(assembly)!,Guid.NewGuid().ToString("N")+".local.json");
        try
        {
            var definition=new LocalApplicationManifest(1,"fixture.app","将棋テスト","independent local app",Path.GetFileName(assembly));
            File.WriteAllText(manifestPath,JsonSerializer.Serialize(definition,LocalApplicationRequest.Json));
            var catalog=new LocalApplicationCatalog(Path.Combine(directory,"apps.local.json"));
            Require(catalog.Load().Count==0,"fresh catalog is empty");catalog.Register(manifestPath);catalog.Register(manifestPath);
            Require(catalog.Load().Count==1,"register is idempotent by application ID");
            Require(LocalApplicationManifest.Read(manifestPath).GameRecordDirectory is null,
                "legacy manifests do not declare a game record folder");
            Require(LocalApplicationManifest.Read(manifestPath).GetLobbyBadge() is null,
                "A legacy app without a game or badge does not claim a protocol");
            var legacyBadge = definition with { LocalLeagueGame = "Shogi" };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(legacyBadge, LocalApplicationRequest.Json));
            Require(LocalApplicationManifest.Read(manifestPath).GetLobbyBadge() == "SHOGI",
                "A legacy app can display its declared game");
            var leagueDefinition = definition with { LocalLeague = new("Fixture", "Fixture game", "uci", "One", "Two", 12) };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(leagueDefinition, LocalApplicationRequest.Json));
            var leagueManifest = LocalApplicationManifest.Read(manifestPath);
            Require(leagueManifest.LocalLeague == leagueDefinition.LocalLeague && leagueManifest.GetLobbyBadge() == "UCI",
                "A competition can declare its league metadata and supply the lobby badge through its protocol");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(leagueDefinition with
                { LocalLeague = leagueDefinition.LocalLeague! with { GameKey = "../Invalid" } }, LocalApplicationRequest.Json));
            Reject(() => LocalApplicationManifest.Read(manifestPath), "A league game key must be safe for record folder paths.");
            var ownBadge = legacyBadge with { LobbyBadge = "USI" };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(ownBadge, LocalApplicationRequest.Json));
            var makeCard = typeof(KifuwarabeGo2026.GameOasis.Gui.Game1).GetMethod("CreateLocalApplicationHomeItem",
                BindingFlags.Static | BindingFlags.NonPublic)!;
            var card = (LobbyHomeItem)makeCard.Invoke(null, [catalog.Load().Single()])!;
            Require(card.Badge == "USI" && card.IconId is null && card.ModuleId == definition.Id,
                "The lobby uses the app's own badge with the common icon and stable launch ID");
            Require(LobbyHomePresenter.Catalog.Select(item => item.Badge).SequenceEqual(["GTP", "CGOS", "CAPTURE GAME", "SAMPLE"]) &&
                LobbyHomePresenter.Catalog.All(item => item.IconId?.StartsWith("oasis-go.", StringComparison.Ordinal) == true),
                "The bundled Go menu supplies each card label and icon identity");
            var withHost = definition with { PlayRoomHosts = [new("fixture.game", "match")] };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(withHost, LocalApplicationRequest.Json));
            var hostManifest = LocalApplicationManifest.Read(manifestPath);
            Require(hostManifest.PlayRoomHosts?.Single().GameId == "fixture.game" &&
                hostManifest.PlayRoomExecutablePath(manifestPath, hostManifest.PlayRoomHosts.Single()) == assembly,
                "An application can declare a host using its registered executable.");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(withHost with
            { PlayRoomHosts = [new("fixture.game", "match", "../outside.exe")] }, LocalApplicationRequest.Json));
            Reject(() => LocalApplicationManifest.Read(manifestPath), "Play-room host paths must stay inside the registered package.");
            var reportingDefinition = definition with { GameRecordDirectory = "棋譜 Files" };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(reportingDefinition, LocalApplicationRequest.Json));
            Require(LocalApplicationManifest.Read(manifestPath).GameRecordDirectory == "棋譜 Files",
                "game record folder can be reported through the existing manifest schema");
            VerifyRecordFolderReport(manifestPath, directory, definition);
            VerifyLeague(directory);
            var request=new LocalApplicationRequest(1,Guid.NewGuid().ToString("N"),[new("engine","Maple","C:/engines/maple.exe","--a \"two words\"","C:/engines",["USI"])],[new("entry","Maple entry","engine",new System.Collections.Generic.Dictionary<string,string>{{"Threads","3"}})]);
            var path=Path.Combine(directory,"launch with spaces.local.json");var json=JsonSerializer.Serialize(request,LocalApplicationRequest.Json);File.WriteAllText(path,json);
            Require(!json.Contains("password",StringComparison.OrdinalIgnoreCase)&&!json.Contains("identity",StringComparison.OrdinalIgnoreCase)&&!json.Contains("login",StringComparison.OrdinalIgnoreCase),"launch contract has no remote credentials");
            var info=LocalApplicationManifest.Read(manifestPath).StartInfo(manifestPath,path);info.CreateNoWindow=true;
            using(var process=Process.Start(info)!)
            {if(!process.WaitForExit(15000)){process.Kill(true);throw new Exception("Local app fixture did not exit");}Require(process.ExitCode==0,"local app process exits successfully");}
            Require(File.ReadAllText(path+".ack")==request.RequestId,"manifest launch passes intact request path to actual child process");
            var navigation=new LobbyNavigationController();var items=new[]{new LobbyHomeItem(LobbyHomeTarget.LocalApplication,"A","",LobbyHomeAccent.Formal,"app-a"),new LobbyHomeItem(LobbyHomeTarget.LocalApplication,"B","",LobbyHomeAccent.Formal,"app-b")};
            var input=new LobbyHomeInputCoordinator(navigation,items);
            for(var i=0;i<2;i++)
            {
                var point=LobbyPortalLayout.Card(i).Center;var target=TitleScreen.Default.GetHomeTargetHit(point,input.Home);
                Require(target==LobbyHomeTarget.LocalApplication&&input.Activate(target.Value)==LobbyHomeAction.OpenLocalApplication,"dynamic local app card routes through lobby action");
                Require(input.Home.VisibleItems[LobbyPortalLayout.HitCard(point,2)!.Value].ModuleId==items[i].ModuleId,"multiple applications keep distinct IDs");
            }
            var escaped=definition with{Executable="../escape.exe"};File.WriteAllText(manifestPath,JsonSerializer.Serialize(escaped,LocalApplicationRequest.Json));
            Reject(()=>LocalApplicationManifest.Read(manifestPath),"package escape is rejected");
            catalog.Remove("fixture.app");Require(catalog.Load().Count==0,"application registration can be removed");
            Console.WriteLine("PASS: local application registration, dynamic lobby cards, independent child launch, paths with spaces and credential-free request");
        }
        finally{if(File.Exists(manifestPath))File.Delete(manifestPath);Directory.Delete(directory,true);}
    }

    private static void VerifyLeague(string directory)
    {
        var players = Enumerable.Range(1, 4).Select(i => new LeaguePlayer(i.ToString(),
            $"Entry {i}", "engine", "", null, new System.Collections.Generic.Dictionary<string, string>())).ToArray();
        var single = LocalLeague.RoundRobin(players, false).ToArray();
        var doubleRound = LocalLeague.RoundRobin(players, true).ToArray();
        Require(single.Length == 6 && doubleRound.Length == 12, "league produces one or two games per pair");
        Require(doubleRound.Select(fixture => (fixture.First.EntryId, fixture.Second.EntryId)).Distinct().Count() == 12,
            "each direction is played exactly once");
        Require(single.All(fixture => fixture.First != fixture.Second), "a league cannot pair an entry with itself");
        var path = Path.Combine(directory, "league-fixture");
        var result = new LeagueGameResult(LeagueOutcome.SecondWin, "record.sgf", null);
        LocalLeague.Write(path, result);
        Require(LocalLeague.Read<LeagueGameResult>(path) == result && !File.Exists(path + ".tmp"),
            "a complete result is published as a single file");
    }

    private static void VerifyRecordFolderReport(string manifestPath, string dataRoot, LocalApplicationManifest definition)
    {
        var source = new GameRecordFolderSource("records.json", "lobbyData");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(
            definition with { GameRecordFolders = source }, LocalApplicationRequest.Json));
        var configuredSource = LocalApplicationManifest.Read(manifestPath).GameRecordFolders!;
        var reportPath = Path.Combine(dataRoot, "records.json");
        void WriteReport(params GameRecordFolder[] folders) =>
            File.WriteAllText(reportPath, JsonSerializer.Serialize(
                new GameRecordFolderDocument(1, folders), LocalApplicationRequest.Json));

        WriteReport(new("default", "Local", "matches"), new("league", "League", Path.Combine(dataRoot, "rounds")));
        var folders = configuredSource.Read(manifestPath, dataRoot);
        Require(folders.Count == 2 && folders[0].Directory == Path.Combine(dataRoot, "matches") &&
            folders[1].Directory == Path.Combine(dataRoot, "rounds"), "multiple relative and absolute folders are reported");

        WriteReport(new GameRecordFolder("default", "Local", "new location"));
        Require(configuredSource.Read(manifestPath, dataRoot).Single().Directory == Path.Combine(dataRoot, "new location"),
            "reopening the list reads the latest report");

        var services = new LocalApplicationRecordService[]
        {
            new("default", "練習対局") { GameRecordFolderKey = "Shogi", GameRecordFolders = source },
            new("review", "棋譜レビュー") { GameRecordFolderKey = "Shogi", GameRecordDirectory = "reviews" },
        };
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(
            definition with { GameRecordServices = services }, LocalApplicationRequest.Json));
        var declared = LocalApplicationManifest.Read(manifestPath).GameRecordServices!;
        Require(declared.Count == 2 && declared[0].Title == "練習対局" &&
            declared[0].GameRecordFolders!.Read(manifestPath, dataRoot).Single().Directory == Path.Combine(dataRoot, "new location") &&
            declared[1].GameRecordDirectory == "reviews", "Each record service controls its own row and folder source");
        Require(declared[0].StorageId(definition.Id) == "local-app:" + definition.Id &&
            declared[1].StorageId(definition.Id) == $"local-app-record-folder:{definition.Id}:review",
            "The default service retains the old storage ID and additional services have distinct IDs");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(
            definition with { GameRecordServices = [services[0], services[0]] }, LocalApplicationRequest.Json));
        Reject(() => LocalApplicationManifest.Read(manifestPath), "Duplicate record service IDs must be rejected");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(
            definition with { GameRecordServices = services }, LocalApplicationRequest.Json));

        WriteReport(new("same", "Local", "one"), new("same", "League", "two"));
        foreach (var invalid in new[] { configuredSource, configuredSource with { File = "../outside.json" } })
        {
            try { invalid.Read(manifestPath, dataRoot); }
            catch (InvalidDataException) { continue; }
            throw new Exception("Invalid record-folder reports and escaping report paths must be rejected.");
        }
    }

    public static int Fixture(string path)
    {var request=LocalApplicationRequest.Read(path);File.WriteAllText(path+".ack",request.RequestId);return 0;}
    private static void Require(bool value,string message){if(!value)throw new Exception(message);}
    private static void Reject(Action action,string message){try{action();}catch(FormatException){return;}throw new Exception(message);}
}
