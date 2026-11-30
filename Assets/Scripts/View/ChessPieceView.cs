using UnityEngine;

/// <summary>One persistent piece. Pose is expressed in board coordinates, so resizing is safe mid-animation.</summary>
public sealed class ChessPieceView : MonoBehaviour
{
    public ChessPiece Piece { get; private set; }
    public Vector2 Home { get; private set; }
    public Vector2 Pose { get; private set; }
    public float Size { get; private set; } = 1f;
    public float Opacity { get; private set; } = 1f;
    public int Order { get; private set; } = 20;
    SpriteRenderer face, shadow, nextFace;
    TextMesh label;
    Vector2 selectionOffset;
    float selectionSize = 1f;
    bool selected;
    float blend;

    public void Initialize(ChessPiece piece, Vector2 home, Sprite sprite)
    {
        Home = Pose = home;
        shadow = NewRenderer("Soft shadow", 19);
        face = NewRenderer("Piece art", 20);
        nextFace = NewRenderer("Promotion art", 21);
        SetPiece(piece, sprite);
    }
    SpriteRenderer NewRenderer(string title, int order)
    {
        var child = new GameObject(title);
        child.transform.SetParent(transform, false);
        var r = child.AddComponent<SpriteRenderer>(); r.sortingOrder = order;
        return r;
    }
    public void SetPiece(ChessPiece piece, Sprite sprite)
    {
        Piece = piece; face.sprite = shadow.sprite = sprite; nextFace.sprite = null; blend = 0;
        name = piece.Color + "_" + piece.Type;
    }
    public void SetFallback(string text)
    {
        var go = new GameObject("Fallback label"); go.transform.SetParent(transform, false);
        label = go.AddComponent<TextMesh>(); label.text = text; label.fontSize = 80;
        label.characterSize = .4f; label.anchor = TextAnchor.MiddleCenter;
        label.color = Piece.Color == ChessColor.White ? Color.black : Color.white;
    }
    public void BeginMorph(Sprite sprite) { nextFace.sprite = sprite; }
    public void Morph(float t) { blend = t; }
    public void Select(bool value) { selected = value; }
    public void SetPose(Vector2 position, float size = 1, float alpha = 1, int order = 40)
    { Pose = position; Size = size; Opacity = alpha; Order = order; }
    public void Settle(Vector2 square)
    { Pose = square; Size = Opacity = 1; Order = 20; }
    public void Render(Vector2 bottomLeft, float cell, float artScale)
    {
        float dt = Time.unscaledDeltaTime;
        selectionSize = Mathf.Lerp(selectionSize, selected ? 1.065f : 1, 1 - Mathf.Exp(-dt * 24));
        selectionOffset = Vector2.Lerp(selectionOffset, selected ? Vector2.up * .035f : Vector2.zero, 1 - Mathf.Exp(-dt * 24));
        transform.position = bottomLeft + (Pose + Vector2.one * .5f + selectionOffset) * cell;
        transform.localScale = Vector3.one * cell;
        Fit(face, artScale * Size * selectionSize);
        Fit(nextFace, artScale * Size * selectionSize);
        Fit(shadow, artScale * Size * selectionSize);
        shadow.transform.localPosition = new Vector3(.025f, -.045f, 0);
        int order = selected ? Mathf.Max(30, Order) : Order;
        face.sortingOrder = order; nextFace.sortingOrder = order + 1; shadow.sortingOrder = order - 1;
        face.color = new Color(1, 1, 1, Opacity * (1 - blend));
        nextFace.color = new Color(1, 1, 1, Opacity * blend);
        shadow.color = new Color(.03f, .025f, .02f, .22f * Opacity);
        if (label != null)
        {
            label.text = Piece.Type.ToString().Substring(0, 1);
            label.GetComponent<MeshRenderer>().sortingOrder = order + 2;
            var c = label.color; c.a = Opacity; label.color = c;
        }
    }
    static void Fit(SpriteRenderer renderer, float scale)
    {
        if (renderer.sprite == null) return;
        var bounds = renderer.sprite.bounds;
        renderer.transform.localScale = Vector3.one * (scale / Mathf.Max(bounds.size.x, bounds.size.y, .001f));
        // Correct non-centered sprite pivots without changing source images.
        renderer.transform.localPosition = -Vector3.Scale(bounds.center, renderer.transform.localScale);
    }
}
