using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Presentation coordinator. ChessGame owns all rules; only this class commits moves to the view.</summary>
public partial class ChessBoardView : MonoBehaviour
{
    [Header("Original piece art (King, Queen, Rook, Bishop, Knight, Pawn)")]
    public Sprite[] whitePieceSprites = new Sprite[6];
    public Sprite[] blackPieceSprites = new Sprite[6];
    [Header("Board")]
    [Range(.5f,.95f)] public float boardFill = .84f;
    public Vector2 boardOffset;
    public Color lightSquare = new Color(.86f,.84f,.75f);
    public Color darkSquare = new Color(.29f,.39f,.37f);
    public Color borderColor = new Color(.12f,.18f,.18f);
    [Range(.5f,.84f)] public float pieceScale = .76f;
    [Header("Animation (unscaled seconds)")]
    [Min(.01f)] public float moveDuration = .26f;
    [Min(.01f)] public float captureDuration = .18f;
    [Min(.01f)] public float landingDuration = .12f;
    [Min(.01f)] public float undoDuration = .26f;
    [Min(.01f)] public float promotionDuration = .32f;
    [Min(.01f)] public float restartDuration = .5f;
    [Min(.1f)] public float hintPeriod = 1f;
    public bool IsAnimating { get; private set; }
    public ChessGame Game => game;
    ChessGame game;
    Camera mainCamera;
    Sprite solidSprite, dotSprite, ringSprite, fallbackWhiteSprite, fallbackBlackSprite;
    Vector2 boardBottomLeft;
    float squareSize;
    readonly ChessPieceView[,] pieces = new ChessPieceView[8,8];
    readonly List<ChessPieceView> allPieces = new List<ChessPieceView>(32);
    readonly List<VisualMove> history = new List<VisualMove>();
    readonly List<ChessMove> pendingPromotion = new List<ChessMove>();
    int selectedX = -1, selectedY = -1;
    ChessMove? lastMove;
    ChessGameResult result;
    string status;
    bool canClaim;
    float promotionOpened;
    sealed class VisualMove
    {
        public ChessMove Move;
        public ChessPiece Before;
        public ChessPieceView Moving, Captured, Rook;
        public Vector2 CaptureSquare;
    }
    void Start()
    {
        mainCamera = Camera.main;
        if (mainCamera == null) { Debug.LogError("ChessBoardView needs Main Camera."); enabled = false; return; }
        mainCamera.orthographic = true;
        mainCamera.backgroundColor = new Color(.055f,.08f,.09f);
        game = new ChessGame(); CreateRuntimeSprites(); CreateBoardEffects();
        for (int x=0;x<8;x++) for(int y=0;y<8;y++)
        {
            var piece = game.GetPiece(x,y); if(piece.IsEmpty) continue;
            var go = new GameObject(piece.Color + "_" + piece.Type); go.transform.SetParent(transform,false);
            var view = go.AddComponent<ChessPieceView>();
            var sprite = GetPieceSprite(piece);
            view.Initialize(piece, new Vector2(x,y), Art(piece));
            if (sprite == null) view.SetFallback(GetPieceLetter(piece.Type));
            pieces[x,y] = view; allPieces.Add(view);
        }
        RefreshState(); Layout();
    }
    Sprite Art(ChessPiece p) => GetPieceSprite(p) ?? (p.Color == ChessColor.White ? fallbackWhiteSprite : fallbackBlackSprite);
    void Update()
    {
        if(game == null) return;
        Layout();
        if(IsAnimating || pendingPromotion.Count>0 || result != ChessGameResult.Ongoing) return;
        Vector2 pointer;
        if(Input.touchCount>0)
        {
            var touch=Input.GetTouch(0); if(touch.phase!=TouchPhase.Began) return; pointer=touch.position;
        }
        else { if(!Input.GetMouseButtonDown(0)) return; pointer=Input.mousePosition; }
        if(pointer.y > Screen.height - HeaderHeight) return;
        Vector3 world=mainCamera.ScreenToWorldPoint(new Vector3(pointer.x,pointer.y,-mainCamera.transform.position.z));
        Vector2 grid=((Vector2)world-boardBottomLeft)/squareSize;
        int x=Mathf.FloorToInt(grid.x), y=Mathf.FloorToInt(grid.y);
        if(x<0||x>7||y<0||y>7) return;
        HandleSquareClick(x,y);
    }
    void LateUpdate()
    {
        if(game==null) return;
        foreach(var p in allPieces) if(p.gameObject.activeSelf) p.Render(boardBottomLeft,squareSize,pieceScale);
        RenderEffects();
    }
    void Layout()
    {
        var safe=Screen.safeArea;
        float availableHeight=Mathf.Max(1,safe.height-HeaderHeight-32*UiScale);
        float size=Mathf.Min(safe.width,availableHeight)*boardFill;
        var screenCenter=new Vector3(safe.center.x,safe.y+availableHeight*.5f, -mainCamera.transform.position.z);
        var center=(Vector2)mainCamera.ScreenToWorldPoint(screenCenter)+(Vector2)transform.position+boardOffset;
        squareSize = size / Mathf.Max(1,mainCamera.pixelHeight) * mainCamera.orthographicSize * 2 / 8;
        boardBottomLeft=center-Vector2.one*squareSize*4;
    }
    void HandleSquareClick(int x,int y)
    {
        if(IsAnimating || result!=ChessGameResult.Ongoing || pendingPromotion.Count>0) return;
        if(selectedX==x && selectedY==y) { ClearSelection(); return; }
        if(selectedX>=0)
        {
            var choices=game.GetLegalMovesFromTo(selectedX,selectedY,x,y);
            if(choices.Count>0)
            {
                if(choices.Count>1 && choices[0].Promotion!=ChessPieceType.None)
                { pendingPromotion.AddRange(choices); promotionOpened=Time.unscaledTime; return; }
                RequestMove(choices[0]); return;
            }
        }
        ClearSelection();
        var p=game.GetPiece(x,y);
        if(!p.IsEmpty && p.Color==game.Turn) { selectedX=x; selectedY=y; pieces[x,y].Select(true); }
        RefreshHighlights();
    }
    void ClearSelection()
    {
        foreach(var p in allPieces) p.Select(false);
        selectedX=selectedY=-1; RefreshHighlights();
    }
    public bool RequestMove(ChessMove request)
    {
        if(IsAnimating || result!=ChessGameResult.Ongoing) return false;
        var legal=game.GetLegalMovesFromTo(request.FromX,request.FromY,request.ToX,request.ToY);
        ChessMove? chosen=null;
        foreach(var m in legal) if(m.Promotion==request.Promotion || (request.Promotion==ChessPieceType.None && m.Promotion==ChessPieceType.Queen)) { chosen=m; break; }
        if(!chosen.HasValue) return false;
        var move=chosen.Value;
        var record=new VisualMove {Move=move, Moving=pieces[move.FromX,move.FromY], Before=game.GetPiece(move.FromX,move.FromY), CaptureSquare=new Vector2(move.ToX,move.IsEnPassant?move.FromY:move.ToY)};
        record.Captured=pieces[(int)record.CaptureSquare.x,(int)record.CaptureSquare.y];
        if(move.IsCastle) record.Rook=pieces[move.ToX>move.FromX?7:0,move.FromY];
        if(!game.TryMakeMove(move)) return false;
        IsAnimating=true; pendingPromotion.Clear(); ClearSelection();
        CommitMove(record);
        history.Add(record); lastMove=move;
        StartCoroutine(AnimateMove(record)); return true;
    }
    void CommitMove(VisualMove r)
    {
        var m=r.Move;
        if(r.Captured!=null) pieces[(int)r.CaptureSquare.x,(int)r.CaptureSquare.y]=null;
        pieces[m.FromX,m.FromY]=null; pieces[m.ToX,m.ToY]=r.Moving;
        if(r.Rook!=null) { pieces[m.ToX>m.FromX?7:0,m.FromY]=null; pieces[m.ToX>m.FromX?5:3,m.FromY]=r.Rook; }
    }
    IEnumerator AnimateMove(VisualMove r)
    {
        var m=r.Move; Vector2 from=new Vector2(m.FromX,m.FromY), to=new Vector2(m.ToX,m.ToY);
        // Capture finishes before the arriving piece lands: no overlap or sprite replacement.
        if(r.Captured!=null)
        {
            yield return FadePiece(r.Captured,r.CaptureSquare,false);

        }
        yield return Travel(r.Moving,from,to,r.Rook, m.ToX>m.FromX?7:0, m.ToX>m.FromX?5:3, m.FromY,moveDuration);
        if(m.Promotion!=ChessPieceType.None) yield return Morph(r.Moving,game.GetPiece(m.ToX,m.ToY));
        FinishAnimation();
    }
    IEnumerator Travel(ChessPieceView p,Vector2 from,Vector2 to,ChessPieceView rook,int rookFrom,int rookTo,int rank,float duration)
    {
        float total=duration+landingDuration;
        for(float t=0;t<total;t+=Time.unscaledDeltaTime)
        {
            float u=Mathf.Clamp01(t/Mathf.Max(.01f,duration)); float ease=u*u*(3-2*u);
            float lift=Mathf.Sin(u*Mathf.PI)*.07f;
            float size=1+Mathf.Sin(u*Mathf.PI)*.065f;
            if(t>duration) { float v=(t-duration)/Mathf.Max(.01f,landingDuration); size=1-.045f*Mathf.Sin(v*Mathf.PI)* (1-v); }
            p.SetPose(Vector2.Lerp(from,to,ease)+Vector2.up*lift,size);
            if(rook!=null) rook.SetPose(Vector2.Lerp(new Vector2(rookFrom,rank),new Vector2(rookTo,rank),ease)+Vector2.up*lift,size,1,42);
            yield return null;
        }
        p.Settle(to); if(rook!=null) rook.Settle(new Vector2(rookTo,rank));
    }
    IEnumerator FadePiece(ChessPieceView p,Vector2 square,bool appear)
    {
        p.gameObject.SetActive(true);
        for(float t=0;t<captureDuration;t+=Time.unscaledDeltaTime)
        {
            float u=Mathf.Clamp01(t/Mathf.Max(.01f,captureDuration)); float a=appear?u:1-u;
            p.SetPose(square+Vector2.up*(1-a)*.13f,.65f+.35f*a,a,22); yield return null;
        }
        p.Settle(square); p.gameObject.SetActive(appear);
    }
    IEnumerator Morph(ChessPieceView p,ChessPiece target)
    {
        p.BeginMorph(Art(target));
        for(float t=0;t<promotionDuration;t+=Time.unscaledDeltaTime)
        { float u=Mathf.Clamp01(t/Mathf.Max(.01f,promotionDuration)); p.Morph(Mathf.SmoothStep(0,1,u)); p.SetPose(p.Pose,1+.07f*Mathf.Sin(u*Mathf.PI)); yield return null; }
        p.SetPiece(target,Art(target)); p.Settle(p.Pose);
    }
    public void UndoMove()
    {
        if(IsAnimating) return;
        // ClaimDraw is itself undone by the rules without consuming a move.
        if(!game.TryUndo()) { pendingPromotion.Clear(); ClearSelection(); RefreshState(); return; }
        if(history.Count==0) return;
        IsAnimating=true; pendingPromotion.Clear(); ClearSelection();
        var r=history[history.Count-1]; history.RemoveAt(history.Count-1);
        var m=r.Move;
        pieces[m.ToX,m.ToY]=null; pieces[m.FromX,m.FromY]=r.Moving;
        if(r.Rook!=null) { pieces[m.ToX>m.FromX?5:3,m.FromY]=null; pieces[m.ToX>m.FromX?7:0,m.FromY]=r.Rook; }
        if(r.Captured!=null) pieces[(int)r.CaptureSquare.x,(int)r.CaptureSquare.y]=r.Captured;
        StartCoroutine(AnimateUndo(r));
    }
    IEnumerator AnimateUndo(VisualMove r)
    {
        var m=r.Move;
        if(m.Promotion!=ChessPieceType.None) yield return Morph(r.Moving,r.Before);
        yield return Travel(r.Moving,new Vector2(m.ToX,m.ToY),new Vector2(m.FromX,m.FromY),r.Rook,m.ToX>m.FromX?5:3,m.ToX>m.FromX?7:0,m.FromY,undoDuration);
        if(r.Captured!=null) yield return FadePiece(r.Captured,r.CaptureSquare,true);
        lastMove=history.Count>0?(ChessMove?)history[history.Count-1].Move:null; FinishAnimation();
    }
    public void RestartGame()
    {
        if(IsAnimating) return;
        IsAnimating=true; pendingPromotion.Clear(); ClearSelection(); game.Restart(); history.Clear(); lastMove=null;
        StartCoroutine(AnimateRestart());
    }
    IEnumerator AnimateRestart()
    {
        var starts=new Vector2[allPieces.Count]; var alphas=new float[allPieces.Count];
        System.Array.Clear(pieces,0,pieces.Length);
        for(int i=0;i<allPieces.Count;i++) { var p=allPieces[i]; starts[i]=p.Pose; alphas[i]=p.gameObject.activeSelf?p.Opacity:0; p.gameObject.SetActive(true); }
        // Fade out while gathering, swap promoted art only when invisible, then reveal the initial position.
        for(float t=0;t<restartDuration;t+=Time.unscaledDeltaTime)
        {
            float u=Mathf.Clamp01(t/Mathf.Max(.01f,restartDuration)); float a=Mathf.Abs(2*u-1);
            for(int i=0;i<allPieces.Count;i++)
            { var p=allPieces[i]; if(u>=.5f) p.SetPiece(game.GetPiece((int)p.Home.x,(int)p.Home.y),Art(game.GetPiece((int)p.Home.x,(int)p.Home.y))); p.SetPose(Vector2.Lerp(starts[i],p.Home,Mathf.SmoothStep(0,1,u)),.88f+.12f*a,u<.5f?a*alphas[i]:a); }
            yield return null;
        }
        foreach(var p in allPieces) { p.Settle(p.Home); pieces[(int)p.Home.x,(int)p.Home.y]=p; }
        FinishAnimation();
    }
    void FinishAnimation() { IsAnimating=false; RefreshState(); }
    void RefreshState() { result=game.GetGameResult(); status=game.GetStatusText(); canClaim=game.CanClaimDraw(); RefreshHighlights(); }
    void OnDisable()
    {
        StopAllCoroutines();
        // Complete the committed transaction when the component or its parent is disabled.
        if(game==null || !IsAnimating) return;
        foreach(var p in allPieces) { p.Select(false); p.gameObject.SetActive(false); }
        // Restart already cleared the map; reconstruct its original identities.
        bool empty=true;
        foreach(var p in pieces) if(p!=null) { empty=false; break; }
        if(empty) foreach(var p in allPieces) pieces[(int)p.Home.x,(int)p.Home.y]=p;
        for(int x=0;x<8;x++) for(int y=0;y<8;y++)
        {
            var p=pieces[x,y]; if(p==null) continue;
            p.SetPiece(game.GetPiece(x,y),Art(game.GetPiece(x,y))); p.Settle(new Vector2(x,y)); p.gameObject.SetActive(true);
        }
        IsAnimating=false; RefreshState();
    }
}
