using UnityEngine;

public partial class ChessBoardView
{
    float UiScale => Mathf.Clamp(Mathf.Min(Screen.width/600f,Screen.height/700f),.55f,1.6f);
    float HeaderHeight => 112*UiScale+(Screen.height-Screen.safeArea.yMax);
    GUIStyle statusStyle,buttonStyle,titleStyle;
    void OnGUI()
    {
        if(game==null) return;
        if(statusStyle==null)
        {
            statusStyle=new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,wordWrap=true };
            buttonStyle=new GUIStyle(GUI.skin.button); titleStyle=new GUIStyle(statusStyle) {fontStyle=FontStyle.Bold};
        }
        float s=UiScale; statusStyle.fontSize=Mathf.RoundToInt(19*s); buttonStyle.fontSize=Mathf.RoundToInt(16*s); titleStyle.fontSize=Mathf.RoundToInt(23*s);
        var safe=Screen.safeArea; float top=Screen.height-safe.yMax;
        GUI.color=new Color(.9f,.88f,.79f);
        GUI.Label(new Rect(safe.x+12*s,top+6*s,safe.width-24*s,40*s),IsAnimating?"Moving…":status,statusStyle);
        float w=(safe.width-40*s)/3, y=top+52*s;
        GUI.enabled=!IsAnimating;
        if(GUI.Button(new Rect(safe.x+12*s,y,w,42*s),"Undo",buttonStyle)) UndoMove();
        if(GUI.Button(new Rect(safe.x+20*s+w,y,w,42*s),"Restart",buttonStyle)) RestartGame();
        GUI.enabled=!IsAnimating && canClaim && pendingPromotion.Count==0;
        if(GUI.Button(new Rect(safe.x+28*s+2*w,y,w,42*s),"Claim draw",buttonStyle)) {game.ClaimDraw();RefreshState();}
        GUI.enabled=true; GUI.color=Color.white;
        if(pendingPromotion.Count>0) DrawPromotionPanel();
        if(result!=ChessGameResult.Ongoing && !IsAnimating)
        { GUI.color=new Color(.95f,.78f,.43f); GUI.Label(new Rect(safe.x,safe.yMax-42*s,safe.width,36*s),status,titleStyle); GUI.color=Color.white; }
    }
    void DrawPromotionPanel()
    {
        float s=UiScale; float u=Mathf.Clamp01((Time.unscaledTime-promotionOpened)/.16f);
        GUI.color=new Color(0,0,0,.72f*u); GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        float width=Mathf.Min(Screen.safeArea.width-28*s,540*s),height=190*s;
        float x=Screen.safeArea.center.x-width*.5f,y=Screen.height-Screen.safeArea.center.y-height*.5f+(1-u)*12*s;
        GUI.color=new Color(.12f,.18f,.18f,u); GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);
        GUI.color=new Color(.93f,.83f,.58f,u); GUI.Label(new Rect(x,y+10*s,width,36*s),"Choose your promotion",titleStyle);
        float cell=(width-24*s)/4;
        for(int i=0;i<pendingPromotion.Count;i++)
        {
            var move=pendingPromotion[i]; var rect=new Rect(x+12*s+i*cell,y+54*s,cell-6*s,118*s);
            GUI.color=new Color(1,1,1,u);
            if(GUI.Button(rect,GUIContent.none,buttonStyle)) {RequestMove(move); return;}
            var sprite=Art(new ChessPiece(move.Promotion,game.Turn));
            if(sprite!=null)
            {
                var r=sprite.textureRect; var uv=new Rect(r.x/sprite.texture.width,r.y/sprite.texture.height,r.width/sprite.texture.width,r.height/sprite.texture.height);
                float art=66*s; GUI.DrawTextureWithTexCoords(new Rect(rect.center.x-art*.5f,rect.y+6*s,art,art),sprite.texture,uv,true);
            }
            GUI.Label(new Rect(rect.x,rect.yMax-35*s,rect.width,28*s),move.Promotion.ToString(),statusStyle);
        }
        GUI.color=Color.white;
    }
}
