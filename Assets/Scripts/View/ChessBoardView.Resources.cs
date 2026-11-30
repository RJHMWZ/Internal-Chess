using UnityEngine;
public partial class ChessBoardView
{
    private Sprite GetPieceSprite(ChessPiece piece)
    {
        int index = GetPieceSpriteIndex(piece.Type);

        Sprite[] sprites = piece.Color == ChessColor.White
            ? whitePieceSprites
            : blackPieceSprites;

        if (sprites == null ||
            index < 0 ||
            index >= sprites.Length)
            return null;

        return sprites[index];
    }

    private int GetPieceSpriteIndex(ChessPieceType type)
    {
        switch (type)
        {
            case ChessPieceType.King: return 0;
            case ChessPieceType.Queen: return 1;
            case ChessPieceType.Rook: return 2;
            case ChessPieceType.Bishop: return 3;
            case ChessPieceType.Knight: return 4;
            case ChessPieceType.Pawn: return 5;
            default: return -1;
        }
    }

    private string GetPieceLetter(ChessPieceType type)
    {
        switch (type)
        {
            case ChessPieceType.King: return "K";
            case ChessPieceType.Queen: return "Q";
            case ChessPieceType.Rook: return "R";
            case ChessPieceType.Bishop: return "B";
            case ChessPieceType.Knight: return "N";
            case ChessPieceType.Pawn: return "P";
            default: return "";
        }
    }

    private void CreateRuntimeSprites()
    {
        // 白色方块
        Texture2D solidTexture = new Texture2D(1, 1);

        solidTexture.SetPixel(0, 0, Color.white);
        solidTexture.Apply();

        solidSprite = Sprite.Create(
            solidTexture,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1
        );

        dotSprite = CreateMarkerSprite(false);
        ringSprite = CreateMarkerSprite(true);

        fallbackWhiteSprite = CreateFallbackPieceSprite(
            new Color(0.96f, 0.88f, 0.71f),
            new Color(0.12f, 0.12f, 0.12f)
        );

        fallbackBlackSprite = CreateFallbackPieceSprite(
            new Color(0.15f, 0.15f, 0.17f),
            new Color(0.82f, 0.82f, 0.82f)
        );
    }

    private Sprite CreateMarkerSprite(bool ring)
    {
        const int size = 128;

        Texture2D texture = new Texture2D(
            size, size, TextureFormat.RGBA32, false
        );

        texture.filterMode = FilterMode.Bilinear;

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;

                float distance = Mathf.Sqrt(nx * nx + ny * ny);

                float alpha = ring
                    ? Mathf.SmoothStep(0,1,(distance-.33f)/.025f) * (1-Mathf.SmoothStep(.455f,.485f,distance))
                    : 1-Mathf.SmoothStep(.27f,.48f,distance);
                texture.SetPixel(x,y,new Color(1,1,1,alpha));
            }
        }

        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
    }

    private Sprite CreateFallbackPieceSprite(
        Color fill,
        Color outline)
    {
        const int size = 128;

        Texture2D texture = new Texture2D(
            size, size, TextureFormat.RGBA32, false
        );

        texture.filterMode = FilterMode.Bilinear;

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;

                float distance = Mathf.Sqrt(nx * nx + ny * ny);

                Color color = Color.clear;

                if (distance < 0.39f)
                    color = fill;
                else if (distance < 0.48f)
                    color = outline;

                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
    }


    private void OnDestroy()
    {
        foreach (var sprite in new[] { solidSprite, dotSprite, ringSprite, fallbackWhiteSprite, fallbackBlackSprite })
        {
            if (sprite == null) continue;
            Destroy(sprite.texture); Destroy(sprite);
        }
    }
}
