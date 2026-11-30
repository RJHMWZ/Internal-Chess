using System.Collections.Generic;
using UnityEngine;

public partial class ChessBoardView
{
    sealed class BoardVisual
    {
        public SpriteRenderer Renderer;
        public Vector2 Square;
        public float Scale, Alpha, Target;
        public Color Tint;
        public bool Pulse;
    }
    readonly List<BoardVisual> effects=new List<BoardVisual>(192);
    readonly List<BoardVisual> hints=new List<BoardVisual>(64);
    readonly List<BoardVisual> lastHints=new List<BoardVisual>(2);
    BoardVisual selection,check;
    SpriteRenderer rim,frame,boardShadow;
    SpriteRenderer NewSprite(string title,Sprite sprite,Color color,int order)
    {
        var go=new GameObject(title); go.transform.SetParent(transform,false);
        var sr=go.AddComponent<SpriteRenderer>(); sr.sprite=sprite; sr.color=color; sr.sortingOrder=order; return sr;
    }
    BoardVisual Effect(string title,Vector2 square,Sprite sprite,Color tint,float scale,int order)
    {
        var e=new BoardVisual { Renderer=NewSprite(title,sprite,Color.clear,order), Square=square, Tint=tint, Scale=scale };
        effects.Add(e); return e;
    }
    void CreateBoardEffects()
    {
        boardShadow=NewSprite("Board shadow",solidSprite,new Color(0,0,0,.28f),-4);
        frame=NewSprite("Board frame",solidSprite,borderColor,-3);
        rim=NewSprite("Brass inlay",solidSprite,new Color(.58f,.52f,.35f),-2);
        for(int x=0;x<8;x++) for(int y=0;y<8;y++)
        { var e=Effect("Square "+x+","+y,new Vector2(x,y),solidSprite,(x+y)%2==1?lightSquare:darkSquare,1,0); e.Alpha=e.Target=1; }
        for(int i=0;i<2;i++) lastHints.Add(Effect("Last move",Vector2.zero,solidSprite,new Color(.93f,.66f,.23f,.3f),1,2));
        selection=Effect("Selection",Vector2.zero,solidSprite,new Color(.88f,.77f,.4f,.30f),1,3);
        check=Effect("King warning",Vector2.zero,solidSprite,new Color(.85f,.19f,.17f,.53f),1,4); check.Pulse=true;
        for(int i=0;i<64;i++) hints.Add(Effect("Legal move",Vector2.zero,dotSprite,Color.white,.25f,8));
    }
    void RefreshHighlights()
    {
        if(selection==null) return;
        for(int i=0;i<lastHints.Count;i++) lastHints[i].Target=lastMove.HasValue?1:0;
        if(lastMove.HasValue)
        { var m=lastMove.Value; lastHints[0].Square=new Vector2(m.FromX,m.FromY); lastHints[1].Square=new Vector2(m.ToX,m.ToY); }
        selection.Target=selectedX>=0?1:0;
        if(selectedX>=0) selection.Square=new Vector2(selectedX,selectedY);
        foreach(var h in hints) h.Target=0;
        if(selectedX>=0 && !IsAnimating)
        {
            var moves=game.GetLegalMovesFrom(selectedX,selectedY); var seen=new HashSet<int>(); int i=0;
            foreach(var move in moves)
            {
                if(!seen.Add(move.ToX+move.ToY*8)) continue;
                var h=hints[i++]; bool capture=move.IsEnPassant||!game.GetPiece(move.ToX,move.ToY).IsEmpty;
                h.Square=new Vector2(move.ToX,move.ToY); h.Renderer.sprite=capture?ringSprite:dotSprite;
                h.Tint=capture?new Color(.84f,.32f,.27f,.88f):new Color(.22f,.55f,.43f,.78f);
                h.Scale=capture?1.65f:.5f; h.Target=1; h.Pulse=true;
            }
        }
        check.Target=0;
        if(game.IsInCheck(game.Turn))
            for(int x=0;x<8;x++) for(int y=0;y<8;y++)
            { var p=game.GetPiece(x,y); if(p.Type==ChessPieceType.King && p.Color==game.Turn) {check.Square=new Vector2(x,y); check.Target=1;} }
    }
    void RenderEffects()
    {
        Vector2 center=boardBottomLeft+Vector2.one*squareSize*4;
        boardShadow.transform.position=center+new Vector2(.07f,-.10f)*squareSize;
        boardShadow.transform.localScale=Vector3.one*squareSize*8.40f;
        frame.transform.position=rim.transform.position=center;
        frame.transform.localScale=Vector3.one*squareSize*8.32f;
        rim.transform.localScale=Vector3.one*squareSize*8.06f;
        float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*Mathf.PI*2/Mathf.Max(.1f,hintPeriod));
        foreach(var e in effects)
        {
            e.Alpha=Mathf.MoveTowards(e.Alpha,e.Target,Time.unscaledDeltaTime*7);
            e.Renderer.transform.position=boardBottomLeft+(e.Square+Vector2.one*.5f)*squareSize;
            e.Renderer.transform.localScale=Vector3.one*squareSize*e.Scale*(e.Pulse?.96f+.04f*pulse:1);
            var color=e.Tint; color.a*=e.Alpha*(e.Pulse?.72f+.28f*pulse:1); e.Renderer.color=color;
        }
        if(!IsAnimating && result!=ChessGameResult.Ongoing && result!=ChessGameResult.Draw)
        {
            var king=pieces[(int)check.Square.x,(int)check.Square.y];
            if(king!=null) king.SetPose(king.Pose,1-.018f*pulse,1,20);
        }
    }
}
