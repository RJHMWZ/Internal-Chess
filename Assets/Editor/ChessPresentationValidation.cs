#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Editor-only integration suite, including real coroutine animation. No player test code is shipped.</summary>
[InitializeOnLoad]
public static class ChessPresentationValidation
{
    static IEnumerator suite;
    static ChessBoardView view;
    static readonly List<string> report=new List<string>();
    static double deadline;
    static string Command => Path.GetFullPath("Temp/ChessPresentation.command");
    static string Report => Path.GetFullPath("Logs/ChessPresentationValidation.txt");
    static ChessPresentationValidation()
    {
        EditorApplication.update+=Tick;
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("ChessPresentationValidation",false))
            { report.Clear(); deadline=EditorApplication.timeSinceStartup+180; suite=Run(); }
        };
    }
    [MenuItem("Chess/Validate presentation in Play Mode")]
    public static void Begin()
    {
        if(EditorApplication.isPlaying) return;
        SessionState.SetBool("ChessPresentationValidation",true);
        EditorApplication.isPlaying=true;
    }
    static void Tick()
    {
        if(File.Exists(Command) && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            string command=File.ReadAllText(Command).Trim(); File.Delete(Command);
            if(command=="run") { Setup(); Begin(); }
        }
        if(suite==null) return;
        try
        {
            if(EditorApplication.timeSinceStartup>deadline) throw new Exception("Animation timeout");
            if(!suite.MoveNext()) { suite=null; Finish("PASS"); }
        }
        catch(Exception e) { suite=null; report.Add(e.ToString()); Debug.LogException(e); Finish("FAIL"); }
    }
    static void Finish(string outcome)
    {
        Directory.CreateDirectory("Logs"); File.WriteAllText(Report,outcome+"\n"+string.Join("\n",report));
        SessionState.SetBool("ChessPresentationValidation",false);
        Debug.Log("Chess presentation validation: "+outcome+". "+Report);
        // Leave the clean initial board running for visual inspection.
    }
    static void Setup()
    {
        var board=UnityEngine.Object.FindObjectOfType<ChessBoardView>();
        if(board==null) throw new Exception("Open Assets/Scenes/ChessGame.unity first");
        board.boardFill=.88f; board.pieceScale=.76f;
        board.lightSquare=new Color(.86f,.84f,.75f); board.darkSquare=new Color(.29f,.39f,.37f); board.borderColor=new Color(.12f,.18f,.18f);
        Camera.main.backgroundColor=new Color(.055f,.08f,.09f);
        Directory.CreateDirectory("Assets/Prefabs");
        PrefabUtility.SaveAsPrefabAsset(board.gameObject,"Assets/Prefabs/ChessBoard.prefab");
        EditorSceneManager.MarkSceneDirty(board.gameObject.scene); EditorSceneManager.SaveScene(board.gameObject.scene);
        AssetDatabase.Refresh();
    }
    static object Field(string name) => typeof(ChessBoardView).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
    static ChessPieceView[,] Pieces => (ChessPieceView[,])Field("pieces");
    static void Assert(bool ok,string text) { if(!ok) throw new Exception(text); }
    static void Verify(string label)
    {
        var map=Pieces; int visible=0;
        for(int x=0;x<8;x++) for(int y=0;y<8;y++)
        {
            var model=view.Game.GetPiece(x,y); var p=map[x,y];
            Assert(model.IsEmpty?p==null:p!=null,"Map mismatch "+label+" "+x+","+y);
            if(p==null) continue; visible++;
            Assert(p.Piece.Type==model.Type && p.Piece.Color==model.Color,"Art mismatch "+label);
            Assert(p.gameObject.activeSelf && Vector2.Distance(p.Pose,new Vector2(x,y))<.001f,"Pose mismatch "+label);
        }
        var all=(List<ChessPieceView>)Field("allPieces"); int active=0;
        foreach(var p in all) if(p.gameObject.activeSelf) active++;
        Assert(all.Count==32 && active==visible,"Persistent object count "+label);
        report.Add(label+" OK; active="+active);
    }
    static ChessMove Move(string text)
    {
        var promotion=text.Length>4?(text[4]=='n'?ChessPieceType.Knight:text[4]=='r'?ChessPieceType.Rook:text[4]=='b'?ChessPieceType.Bishop:ChessPieceType.Queen):ChessPieceType.None;
        return new ChessMove(text[0]-'a',text[1]-'1',text[2]-'a',text[3]-'1',promotion);
    }
    static IEnumerator Play(string text,bool sample=false)
    {
        var m=Move(text); var p=Pieces[m.FromX,m.FromY]; var from=p.Pose;
        Assert(view.RequestMove(m),"Rejected move "+text);
        Assert(!view.RequestMove(m),"Repeated click accepted");
        if(sample)
        {
            double until=EditorApplication.timeSinceStartup+.12;
            while(EditorApplication.timeSinceStartup<until) yield return null;
            Assert(view.IsAnimating && Vector2.Distance(p.Pose,from)>.001f && Vector2.Distance(p.Pose,new Vector2(m.ToX,m.ToY))>.001f,"No intermediate motion");
        }
        while(view.IsAnimating) yield return null;
        Verify(text);
    }
    // Flatten nested enumerators explicitly, keeping the test runner independent of NUnit packages.
    static IEnumerator Run()
    {
        while((view=UnityEngine.Object.FindObjectOfType<ChessBoardView>())==null || view.Game==null) yield return null;
        Verify("Initial");
        foreach(var e in Sequence()) while(e.MoveNext()) yield return null;
    }
    static IEnumerable<IEnumerator> Sequence()
    {
        yield return Play("e2e4",true); yield return Play("d7d5"); yield return Play("e4d5");
        yield return Undo("Capture undo"); yield return Undo("Normal undo"); yield return Reset();
        foreach(string m in new[]{"e2e4","a7a6","e4e5","d7d5","e5d6"}) yield return Play(m);
        Assert(Pieces[3,4]==null,"En passant captured square"); yield return Undo("En passant undo"); yield return Reset();
        foreach(string m in new[]{"e2e4","e7e5","g1f3","b8c6","f1c4","g8f6","e1g1"}) yield return Play(m);
        Assert(Pieces[5,0].Piece.Type==ChessPieceType.Rook,"Castling rook"); yield return Undo("Castle undo"); yield return Reset();
        foreach(string m in new[]{"d2d4","d7d5","b1c3","b8c6","c1f4","c8f5","d1d2","d8d7","e1c1"}) yield return Play(m);
        yield return Undo("Queenside castle undo"); yield return Reset();
        foreach(string m in new[]{"a2a4","h7h5","a4a5","h5h4","a5a6","h4h3","a6b7","h3g2","b7a8n"}) yield return Play(m);
        Assert(Pieces[0,7].Piece.Type==ChessPieceType.Knight,"Underpromotion"); yield return Undo("Promotion capture undo"); yield return Reset();
        foreach(string m in new[]{"f2f3","e7e5","g2g4","d8h4"}) yield return Play(m);
        Assert(view.Game.GetGameResult()==ChessGameResult.BlackWin,"Checkmate result"); Assert(!view.RequestMove(Move("a2a3")),"Input after mate");
        Assert(view.Game.IsInCheck(ChessColor.White),"Check detection"); yield return Undo("Checkmate undo"); yield return Reset();
        foreach(string m in new[]{"g1f3","g8f6","f3g1","f6g8","g1f3","g8f6","f3g1","f6g8"}) yield return Play(m);
        Assert(view.Game.CanClaimDraw() && view.Game.ClaimDraw(),"Threefold draw");
        view.UndoMove(); Assert(view.Game.GetGameResult()==ChessGameResult.Ongoing,"Undo draw claim");
        yield return Reset();
        report.Add("Capture, en passant, both castlings, underpromotion, undo, restart, checkmate, threefold claim, duplicate input, intermediate movement verified.");
        ScreenCapture.CaptureScreenshot("Logs/ChessBoardPortrait.png");
    }
    static IEnumerator Undo(string label)
    { view.UndoMove(); while(view.IsAnimating) yield return null; Verify(label); }
    static IEnumerator Reset()
    { view.RestartGame(); while(view.IsAnimating) yield return null; Verify("Restart"); }
}
#endif
