using KifuwarabeGo2026.GameOasis.Contracts.Common;
using KifuwarabeGo2026.GameOasis.Contracts.PlayRoom;
using KifuwarabeGo2026.PlayRoomGui.JsonLines;
using System.Diagnostics;

// Allow an independently implemented host to be checked by the official .NET client.
// Example: --external-board-editor python Samples/External.PlayRoomClient/board_editor_host.py
if (args.Length >= 2 && args[0] == "--external-board-editor")
{
    ProcessStartInfo ExternalStart()
    {
        var start = new ProcessStartInfo(args[1]);
        foreach (var argument in args.Skip(2)) start.ArgumentList.Add(argument);
        return start;
    }
    var original = new ContractDocument("application/x-go-sgf", GameOasisOfficialNames.Go + ".sgf.v1", "(;GM[1]SZ[9]C[外部実装])");
    using (var room = BoardEditorProcessSession.Open(ExternalStart(), CreateLaunch("external-adopt", original)))
    {
        var edited = original with { Content = "(;GM[1]SZ[9]AB[aa]C[採用])" };
        room.ReplacePosition(new BoardEditorPositionUpdate(room.Ready.SessionId, edited));
        var completion = room.Adopt();
        Require(completion.Status == BoardEditorCompletionStatus.Adopted && completion.Position == edited,
            "An independent host must return the edited document through the official client.");
    }
    using (var room = BoardEditorProcessSession.Open(ExternalStart(), CreateLaunch("external-discard", original)))
    {
        var completion = room.Discard();
        Require(completion.Status == BoardEditorCompletionStatus.Discarded && completion.Position is null,
            "An independent host must discard without returning a position.");
    }
    Console.WriteLine("PASS: Official .NET client used an independent Board Editor host.");
    return;
}

var root = FindRepositoryRoot();
var hostPath = Path.Combine(root, "KifuwarabeGo2026.Reference.PlayRoomGui.BoardEditor.JsonLinesHost", "bin", "Release", "net8.0",
    "KifuwarabeGo2026.Reference.PlayRoomGui.BoardEditor.JsonLinesHost.dll");
Require(File.Exists(hostPath), $"Board Editor host must be built: {hostPath}");
var hostAssemblyPath = Path.ChangeExtension(hostPath, ".dll");
var forbiddenReferences = System.Reflection.Assembly.LoadFile(hostAssemblyPath).GetReferencedAssemblies()
    .Select(reference => reference.Name)
    .Where(name => name is not null && (name.Contains("Lobby", StringComparison.Ordinal) ||
        name.Contains("Storage", StringComparison.Ordinal) || name.Contains("GameOasis.Gui", StringComparison.Ordinal) ||
        name.Contains("MonoGame", StringComparison.Ordinal)))
    .ToArray();
Require(forbiddenReferences.Length == 0,
    "The separate Board Editor must not reference Lobby, Storage, the legacy GUI, or MonoGame.");

var initial = new ContractDocument("application/x-go-sgf", GameOasisOfficialNames.Go + ".sgf.v1", "(;GM[1]SZ[9])");
var launch = CreateLaunch("launch-adopt", initial);
using (var room = BoardEditorProcessSession.Open(CreateHostStartInfo(hostPath), launch))
{
    Require(room.Ready.RequestId == launch.RequestId && room.Ready.RoomTypeId == PlayRoomIds.BoardEditor,
        "The separate Board Editor must report ready for the launch request.");
    var edited = initial with { Content = "(;GM[1]SZ[9]AB[aa])" };
    room.ReplacePosition(new BoardEditorPositionUpdate(room.Ready.SessionId, edited));
    var adopted = room.Adopt();
    Require(adopted.Status == BoardEditorCompletionStatus.Adopted && adopted.Position?.Content == edited.Content,
        "ADOPT must return the copied and edited position document to the fake lobby.");
    Require(initial.Content == "(;GM[1]SZ[9])", "Editing in the separate process must not mutate the lobby's source document.");
}

using (var room = BoardEditorProcessSession.Open(CreateHostStartInfo(hostPath), CreateLaunch("launch-discard", initial)))
{
    var discarded = room.Discard();
    Require(discarded.Status == BoardEditorCompletionStatus.Discarded && discarded.Position is null,
        "DISCARD must return to the fake lobby without changing the original position.");
}

var abnormalStart = CreateHostStartInfo(hostPath);
abnormalStart.ArgumentList.Add("--exit-after-open");
using (var room = BoardEditorProcessSession.Open(abnormalStart, CreateLaunch("launch-abnormal", initial)))
{
    var returnedToLobby = false;
    try { _ = room.Adopt(); }
    catch (IOException) { returnedToLobby = true; }
    Require(returnedToLobby, "An abnormal Play Room exit must be detectable so the caller can return to the lobby.");
}

var reviewHostPath = Path.Combine(root, "KifuwarabeGo2026.Reference.PlayRoomGui.Review.JsonLinesHost", "bin", "Release", "net8.0",
    "KifuwarabeGo2026.Reference.PlayRoomGui.Review.JsonLinesHost.dll");
Require(File.Exists(reviewHostPath), $"Review host must be built: {reviewHostPath}");
RequireNoForbiddenReferences(reviewHostPath, "Review");
var gameRecord = new ContractDocument("application/x-go-sgf", GameOasisOfficialNames.Go + ".sgf.v1", "(;GM[1]SZ[9];B[aa];W[bb])");
var reviewLaunch = CreateReviewLaunch("review-position", gameRecord);
using (var review = ReviewProcessSession.Open(CreateHostStartInfo(reviewHostPath), reviewLaunch))
{
    Require(review.Ready.RequestId == reviewLaunch.RequestId && review.Ready.RoomTypeId == PlayRoomIds.Review,
        "The separate Review must report ready for the launch request.");
    var view = review.Navigate(2);
    Require(view.MoveIndex == 2 && view.GameRecord.Content == gameRecord.Content,
        "Review navigation must retain the read-only game record document.");
    var selected = new ContractDocument("application/json", GameOasisOfficialNames.Go + ".position.v1",
        "{\"boardSize\":9,\"moveIndex\":2}");
    var completion = review.UsePosition(2, selected);
    Require(completion.Status == ReviewCompletionStatus.PositionSelected && completion.MoveIndex == 2 &&
            completion.Position?.Content == selected.Content,
        "USE POSITION must return a copied position document to the fake lobby.");
    Require(gameRecord.Content == "(;GM[1]SZ[9];B[aa];W[bb])", "Review must not mutate the source game record.");
}

using (var review = ReviewProcessSession.Open(CreateHostStartInfo(reviewHostPath), CreateReviewLaunch("review-close", gameRecord)))
{
    _ = review.Navigate(1);
}

const string otherGame = "example.other-game";
var otherPosition = new ContractDocument("application/json", otherGame + ".position.v1", "{\"position\":42}");
var otherEditor = CreateLaunch("other-editor", otherPosition) with
{
    GameId = otherGame, PlaySpaceTypeId = new(otherGame), Configuration = new("application/json", otherGame + ".configuration.v1", "{}"),
};
using (var room = BoardEditorProcessSession.Open(CreateHostStartInfo(hostPath), otherEditor))
{
    var replacement = otherPosition with { Content = "{\"position\":43}" };
    room.ReplacePosition(new(room.Ready.SessionId, replacement));
    Require(room.Adopt().Position == replacement, "Board Editor must preserve documents from a new competition.");
}
var otherRecord = new ContractDocument("application/json", otherGame + ".record.v1", "{\"moves\":[42,43]}");
var otherReview = otherEditor with { RequestId = "other-review", RoomTypeId = PlayRoomIds.Review, InitialPosition = otherRecord };
using (var review = ReviewProcessSession.Open(CreateHostStartInfo(reviewHostPath), otherReview))
{
    Require(review.Navigate(1).GameRecord == otherRecord, "Review must retain a competition-independent record.");
    Require(review.UsePosition(1, otherPosition).Position == otherPosition, "Review must return the caller's selected position.");
}

var abnormalReviewStart = CreateHostStartInfo(reviewHostPath);
abnormalReviewStart.ArgumentList.Add("--exit-after-open");
using (var review = ReviewProcessSession.Open(abnormalReviewStart, CreateReviewLaunch("review-abnormal", gameRecord)))
{
    var returnedToLobby = false;
    try { _ = review.Navigate(0); }
    catch (IOException) { returnedToLobby = true; }
    Require(returnedToLobby, "An abnormal Review exit must be detectable so the caller can return to the lobby.");
}

var matchHostPath = Path.Combine(root, "KifuwarabeGo2026.Reference.PlayRoomGui.Match.JsonLinesHost", "bin", "Release", "net8.0",
    "KifuwarabeGo2026.Reference.PlayRoomGui.Match.JsonLinesHost.dll");
Require(File.Exists(matchHostPath), $"Match host must be built: {matchHostPath}");
RequireNoForbiddenReferences(matchHostPath, "Match");
var matchLaunch = CreateMatchLaunch("match-human-versus-human");
using (var match = MatchProcessSession.Open(CreateHostStartInfo(matchHostPath), matchLaunch))
{
    Require(match.Ready.RequestId == matchLaunch.RequestId && match.Ready.RoomTypeId == PlayRoomIds.Match,
        "The separate Match must report ready for the launch request.");

    var initialState = CreateMatchState(0, "black", []);
    var initialView = match.UpdateState(new MatchStateUpdate(match.Ready.SessionId, 0, initialState));
    Require(initialView.Revision == 0 && initialView.State.Content == initialState.Content,
        "Match must display the authoritative initial state without interpreting it.");

    var blackMove = match.SubmitAction(new MatchActionRequest(match.Ready.SessionId, "action-1", "black",
        MatchActionKind.PlayPoint, 2, 3));
    Require(blackMove.ActionId == "action-1", "A human point action must cross the process boundary.");
    var afterBlack = CreateMatchState(1, "white", ["B[cd]"]);
    Require(match.UpdateState(new MatchStateUpdate(match.Ready.SessionId, 1, afterBlack)).State.Content == afterBlack.Content,
        "Only the authoritative caller must advance the displayed position after a submitted action.");

    var whitePass = match.SubmitAction(new MatchActionRequest(match.Ready.SessionId, "action-2", "white",
        MatchActionKind.Pass));
    Require(whitePass.ActionId == "action-2", "A human pass action must cross the process boundary.");
    var afterPass = CreateMatchState(2, "black", ["B[cd]", "W[]"]);
    _ = match.UpdateState(new MatchStateUpdate(match.Ready.SessionId, 2, afterPass));

    var resign = match.SubmitAction(new MatchActionRequest(match.Ready.SessionId, "action-3", "black",
        MatchActionKind.Resign));
    Require(resign.ActionId == "action-3", "A human resignation must cross the process boundary.");
    var finalState = CreateMatchState(3, "finished", ["B[cd]", "W[]", "B[resign]"]);
    var completion = match.Complete(new MatchCompletionCommand(match.Ready.SessionId, finalState, "white", "resignation"));
    Require(completion.Status == MatchCompletionStatus.Finished && completion.WinnerRoleId == "white" &&
            completion.Reason == "resignation" && completion.FinalState?.Content == finalState.Content,
        "A completed human-versus-human match must return the authoritative final state unchanged.");
}

using (var match = MatchProcessSession.Open(CreateHostStartInfo(matchHostPath), CreateMatchLaunch("match-close")))
{
    _ = match.UpdateState(new MatchStateUpdate(match.Ready.SessionId, 0, CreateMatchState(0, "black", [])));
}

var abnormalMatchStart = CreateHostStartInfo(matchHostPath);
abnormalMatchStart.ArgumentList.Add("--exit-after-open");
using (var match = MatchProcessSession.Open(abnormalMatchStart, CreateMatchLaunch("match-abnormal")))
{
    var returnedToLobby = false;
    try { _ = match.SubmitAction(new MatchActionRequest(match.Ready.SessionId, "action-abnormal", "black", MatchActionKind.Pass)); }
    catch (IOException) { returnedToLobby = true; }
    Require(returnedToLobby, "An abnormal Match exit must be detectable so the caller can return to the lobby.");
}

Console.WriteLine("PASS: Fake lobby scenarios passed for separate Board Editor, Review, and Match Play Rooms, including abnormal exits.");

static PlayRoomLaunchRequest CreateLaunch(string requestId, ContractDocument initial) =>
    new(1, requestId, PlayRoomIds.BoardEditor, GameOasisOfficialNames.Go,
        new PlaySpaceTypeId(GameOasisOfficialNames.Go),
        new ContractDocument("application/json", GameOasisOfficialNames.Go + ".configuration.v1", "{}"), initial, []);

static PlayRoomLaunchRequest CreateReviewLaunch(string requestId, ContractDocument gameRecord) =>
    new(1, requestId, PlayRoomIds.Review, GameOasisOfficialNames.Go,
        new PlaySpaceTypeId(GameOasisOfficialNames.Go),
        new ContractDocument("application/json", GameOasisOfficialNames.Go + ".configuration.v1", "{}"), gameRecord, []);

static PlayRoomLaunchRequest CreateMatchLaunch(string requestId) =>
    new(1, requestId, PlayRoomIds.Match, GameOasisOfficialNames.Go,
        new PlaySpaceTypeId(GameOasisOfficialNames.Go),
        new ContractDocument("application/json", GameOasisOfficialNames.Go + ".configuration.v1", "{\"boardSize\":9}"), null,
        [new PlayRoomParticipant("black", "human-black", "Black", "human", "", null),
         new PlayRoomParticipant("white", "human-white", "White", "human", "", null)]);

static ContractDocument CreateMatchState(long revision, string turn, string[] moves) =>
    new("application/json", GameOasisOfficialNames.Go + ".match-state.v1",
        System.Text.Json.JsonSerializer.Serialize(new { boardSize = 9, revision, turn, moves }));

static void RequireNoForbiddenReferences(string executablePath, string roomName)
{
    var assemblyPath = Path.ChangeExtension(executablePath, ".dll");
    var forbidden = System.Reflection.Assembly.LoadFile(assemblyPath).GetReferencedAssemblies()
        .Select(reference => reference.Name)
        .Where(name => name is not null && (name.Contains("Lobby", StringComparison.Ordinal) ||
            name.Contains("Storage", StringComparison.Ordinal) || name.Contains("GameOasis.Gui", StringComparison.Ordinal) ||
            name.Contains("MonoGame", StringComparison.Ordinal)))
        .ToArray();
    Require(forbidden.Length == 0, $"The separate {roomName} must not reference Lobby, Storage, the legacy GUI, or MonoGame.");
}

static ProcessStartInfo CreateHostStartInfo(string assemblyPath)
{
    var startInfo = new ProcessStartInfo("dotnet");
    startInfo.ArgumentList.Add(assemblyPath);
    return startInfo;
}

static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "KifuwarabeGo2026.slnx"))) return directory.FullName;
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Repository root was not found.");
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
