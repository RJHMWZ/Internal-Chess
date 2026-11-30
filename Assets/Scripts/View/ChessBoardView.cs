
using System.Collections.Generic;
using UnityEngine;

public class ChessBoardView : MonoBehaviour
{
    [Header("棋子图片")]
    // 顺序：King、Queen、Rook、Bishop、Knight、Pawn
    public Sprite[] whitePieceSprites = new Sprite[6];
    public Sprite[] blackPieceSprites = new Sprite[6];

    [Header("棋盘设置")]
    [Range(0.5f, 0.9f)]
    public float boardFill = 0.72f;

    public Vector2 boardOffset = Vector2.zero;

    public Color lightSquare = new Color(0.91f, 0.82f, 0.68f);
    public Color darkSquare = new Color(0.48f, 0.30f, 0.19f);
    public Color borderColor = new Color(0.20f, 0.12f, 0.07f);

    [Header("棋子设置")]
    [Range(0.5f, 1f)]
    public float pieceScale = 0.78f;

    // =========================================================
    // 内部数据
    // =========================================================

    private ChessGame game;
    private Camera mainCamera;

    private float squareSize;
    private float boardSize;

    private Vector2 boardBottomLeft;

    private int lastScreenWidth;
    private int lastScreenHeight;

    private Sprite solidSprite;
    private Sprite dotSprite;
    private Sprite ringSprite;

    private Sprite fallbackWhiteSprite;
    private Sprite fallbackBlackSprite;

    private readonly GameObject[,] pieceObjects =
        new GameObject[8, 8];

    private readonly GameObject[,] squareObjects =
        new GameObject[8, 8];

    private readonly List<GameObject> boardObjects =
        new List<GameObject>();

    private readonly List<GameObject> highlightObjects =
        new List<GameObject>();

    private readonly List<ChessMove> viewHistory =
        new List<ChessMove>();

    private int selectedX = -1;
    private int selectedY = -1;

    private ChessMove? lastMove;

    private readonly List<ChessMove> pendingPromotion =
        new List<ChessMove>();

    // =========================================================
    // Unity 生命周期
    // =========================================================

    private void Start()
    {
        game = new ChessGame();

        mainCamera = Camera.main;

        if (mainCamera == null)
        {
            Debug.LogError("ChessBoardView: Main Camera not found.");
            enabled = false;
            return;
        }

        if (!mainCamera.orthographic)
            mainCamera.orthographic = true;

        CreateRuntimeSprites();

        RebuildBoard();

        RefreshPieces();

        RefreshHighlights();

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
    }

    private void Update()
    {
        if (game == null)
            return;

        // 适配屏幕尺寸变化和横竖屏切换
        if (Screen.width != lastScreenWidth ||
            Screen.height != lastScreenHeight)
        {
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;

            RebuildBoard();
            RefreshPieces();
            RefreshHighlights();
        }

        // 游戏结束后不再接受走棋
        if (game.GetGameResult() != ChessGameResult.Ongoing)
            return;

        // 等待玩家选择升变棋子
        if (pendingPromotion.Count > 0)
            return;

        Vector2 screenPosition;

        if (TryGetPointerDown(out screenPosition))
        {
            HandlePointer(screenPosition);
        }
    }

    // =========================================================
    // 1. 输入
    // =========================================================

    private bool TryGetPointerDown(out Vector2 position)
    {
        position = Vector2.zero;

        // 手机触摸
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);

            if (touch.phase == TouchPhase.Began)
            {
                position = touch.position;
                return true;
            }
        }

        // PC鼠标
        if (Input.GetMouseButtonDown(0))
        {
            position = Input.mousePosition;
            return true;
        }

        return false;
    }

    private void HandlePointer(Vector2 screenPosition)
    {
        // 顶部是 OnGUI 控制区域
        if (screenPosition.y > Screen.height - 110f)
            return;

        Vector3 screenPoint = new Vector3(
            screenPosition.x,
            screenPosition.y,
            -mainCamera.transform.position.z
        );

        Vector3 worldPosition =
            mainCamera.ScreenToWorldPoint(screenPoint);

        Vector2 localPosition = new Vector2(
            worldPosition.x - boardBottomLeft.x,
            worldPosition.y - boardBottomLeft.y
        );

        int x = Mathf.FloorToInt(localPosition.x / squareSize);
        int y = Mathf.FloorToInt(localPosition.y / squareSize);

        if (x < 0 || x >= 8 || y < 0 || y >= 8)
            return;

        HandleSquareClick(x, y);
    }

    private void HandleSquareClick(int x, int y)
    {
        ChessPiece clickedPiece = game.GetPiece(x, y);

        if (selectedX >= 0)
        {
            // 尝试移动到目标格子
            List<ChessMove> choices =
                game.GetLegalMovesFromTo(
                    selectedX,
                    selectedY,
                    x,
                    y
                );

            if (choices.Count > 0)
            {
                // 兵升变，需要玩家选择棋子
                if (choices.Count > 1 &&
                    choices[0].Promotion != ChessPieceType.None)
                {
                    pendingPromotion.Clear();
                    pendingPromotion.AddRange(choices);

                    RefreshHighlights();
                    return;
                }

                MakeMove(choices[0]);
                return;
            }

            // 点击自己的另一枚棋子，切换选中
            if (!clickedPiece.IsEmpty &&
                clickedPiece.Color == game.Turn)
            {
                SelectSquare(x, y);
                return;
            }

            ClearSelection();
            return;
        }

        // 尚未选中棋子
        if (!clickedPiece.IsEmpty &&
            clickedPiece.Color == game.Turn)
        {
            SelectSquare(x, y);
        }
    }

    private void SelectSquare(int x, int y)
    {
        selectedX = x;
        selectedY = y;

        RefreshHighlights();
    }

    private void ClearSelection()
    {
        selectedX = -1;
        selectedY = -1;

        RefreshHighlights();
    }

    // =========================================================
    // 2. 执行棋子移动
    // =========================================================

    private void MakeMove(ChessMove move)
    {
        if (!game.TryMakeMove(move))
        {
            Debug.LogWarning("Illegal chess move.");
            return;
        }

        viewHistory.Add(move);
        lastMove = move;

        selectedX = -1;
        selectedY = -1;

        pendingPromotion.Clear();

        RefreshPieces();
        RefreshHighlights();

        Debug.Log(
            "Move: " +
            GetSquareName(move.FromX, move.FromY) +
            " -> " +
            GetSquareName(move.ToX, move.ToY)
        );
    }

    private string GetSquareName(int x, int y)
    {
        return ((char)('a' + x)).ToString() + (y + 1);
    }

    // =========================================================
    // 3. 悔棋和重新开始
    // =========================================================

    private void UndoMove()
    {
        if (!game.TryUndo())
        {
            RefreshHighlights();
            return;
        }

        if (viewHistory.Count > 0)
            viewHistory.RemoveAt(viewHistory.Count - 1);

        lastMove = viewHistory.Count > 0
            ? (ChessMove?)viewHistory[viewHistory.Count - 1]
            : null;

        selectedX = -1;
        selectedY = -1;

        pendingPromotion.Clear();

        RefreshPieces();
        RefreshHighlights();
    }

    private void RestartGame()
    {
        game.Restart();

        viewHistory.Clear();

        lastMove = null;

        selectedX = -1;
        selectedY = -1;

        pendingPromotion.Clear();

        RefreshPieces();
        RefreshHighlights();
    }

    // =========================================================
    // 4. 自动生成棋盘
    // =========================================================

    private void RebuildBoard()
    {
        foreach (GameObject obj in boardObjects)
        {
            if (obj != null)
                Destroy(obj);
        }

        boardObjects.Clear();

        float visibleHeight = mainCamera.orthographicSize * 2f;
        float visibleWidth = visibleHeight * mainCamera.aspect;

        boardSize = Mathf.Min(
            visibleHeight,
            visibleWidth
        ) * boardFill;

        squareSize = boardSize / 8f;

        Vector2 center =
            (Vector2)transform.position + boardOffset;

        boardBottomLeft = center -
            new Vector2(boardSize / 2f, boardSize / 2f);

        // 外框
        GameObject border = new GameObject("BoardBorder");

        border.transform.SetParent(transform, false);

        border.transform.position = new Vector3(
            center.x,
            center.y,
            0.2f
        );

        border.transform.localScale = Vector3.one *
            (boardSize + squareSize * 0.10f);

        SpriteRenderer borderRenderer =
            border.AddComponent<SpriteRenderer>();

        borderRenderer.sprite = solidSprite;
        borderRenderer.color = borderColor;
        borderRenderer.sortingOrder = -1;

        boardObjects.Add(border);

        // 生成64个格子
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                GameObject square = new GameObject(
                    "Square_" + GetSquareName(x, y)
                );

                square.transform.SetParent(transform, false);

                square.transform.position = GetSquarePosition(x, y);

                square.transform.localScale =
                    Vector3.one * squareSize;

                SpriteRenderer sr =
                    square.AddComponent<SpriteRenderer>();

                sr.sprite = solidSprite;

                // a1 是深色，h1 是浅色
                bool isLight = (x + y) % 2 == 1;

                sr.color = isLight
                    ? lightSquare
                    : darkSquare;

                sr.sortingOrder = 0;

                squareObjects[x, y] = square;

                boardObjects.Add(square);
            }
        }
    }

    private Vector3 GetSquarePosition(int x, int y)
    {
        return new Vector3(
            boardBottomLeft.x + (x + 0.5f) * squareSize,
            boardBottomLeft.y + (y + 0.5f) * squareSize,
            0f
        );
    }

    // =========================================================
    // 5. 棋子显示
    // =========================================================

    private void RefreshPieces()
    {
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                if (pieceObjects[x, y] != null)
                    Destroy(pieceObjects[x, y]);

                pieceObjects[x, y] = null;

                ChessPiece piece = game.GetPiece(x, y);

                if (piece.IsEmpty)
                    continue;

                CreatePieceView(x, y, piece);
            }
        }
    }

    private void CreatePieceView(
        int x,
        int y,
        ChessPiece piece)
    {
        GameObject go = new GameObject(
            piece.Color + "_" + piece.Type
        );

        go.transform.SetParent(transform, false);

        go.transform.position = GetSquarePosition(x, y);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();

        Sprite assignedSprite = GetPieceSprite(piece);

        if (assignedSprite != null)
        {
            sr.sprite = assignedSprite;
            sr.color = Color.white;

            float maxDimension = Mathf.Max(
                assignedSprite.bounds.size.x,
                assignedSprite.bounds.size.y
            );

            float scale = squareSize * pieceScale /
                Mathf.Max(maxDimension, 0.001f);

            go.transform.localScale = Vector3.one * scale;
        }
        else
        {
            // 没有图片时使用程序生成的占位棋子
            sr.sprite = piece.Color == ChessColor.White
                ? fallbackWhiteSprite
                : fallbackBlackSprite;

            go.transform.localScale =
                Vector3.one * squareSize * 0.74f;

            CreateFallbackLabel(go, piece);
        }

        sr.sortingOrder = 10;

        pieceObjects[x, y] = go;
    }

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

    private void CreateFallbackLabel(
        GameObject parent,
        ChessPiece piece)
    {
        GameObject label = new GameObject("PieceLabel");

        label.transform.SetParent(parent.transform, false);

        label.transform.localPosition =
            new Vector3(0, 0, -0.02f);

        TextMesh text = label.AddComponent<TextMesh>();

        text.text = GetPieceLetter(piece.Type);
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 100;
        text.characterSize = 0.55f;

        text.color = piece.Color == ChessColor.White
            ? new Color(0.12f, 0.12f, 0.12f)
            : Color.white;

        MeshRenderer mr = label.GetComponent<MeshRenderer>();

        mr.sortingOrder = 11;
    }

    // =========================================================
    // 6. 选中、移动和吃子提示
    // =========================================================

    private void RefreshHighlights()
    {
        foreach (GameObject obj in highlightObjects)
        {
            if (obj != null)
                Destroy(obj);
        }

        highlightObjects.Clear();

        // 上一步移动：橙色
        if (lastMove.HasValue)
        {
            ChessMove last = lastMove.Value;

            AddSquareHighlight(
                last.FromX,
                last.FromY,
                new Color(1f, 0.55f, 0.05f, 0.30f),
                2
            );

            AddSquareHighlight(
                last.ToX,
                last.ToY,
                new Color(1f, 0.55f, 0.05f, 0.30f),
                2
            );
        }

        if (selectedX < 0)
            return;

        // 当前选中格子：黄色
        AddSquareHighlight(
            selectedX,
            selectedY,
            new Color(1f, 0.85f, 0.1f, 0.40f),
            3
        );

        List<ChessMove> moves =
            game.GetLegalMovesFrom(selectedX, selectedY);

        foreach (ChessMove move in moves)
        {
            ChessPiece target = game.GetPiece(
                move.ToX,
                move.ToY
            );

            bool isCapture =
                !target.IsEmpty || move.IsEnPassant;

            if (isCapture)
            {
                // 红色圆环：可以吃子
                AddMarker(
                    move.ToX,
                    move.ToY,
                    ringSprite,
                    new Color(1f, 0.15f, 0.12f, 0.90f),
                    squareSize * 0.75f,
                    5
                );
            }
            else
            {
                // 绿色圆点：可以移动
                AddMarker(
                    move.ToX,
                    move.ToY,
                    dotSprite,
                    new Color(0.10f, 0.85f, 0.25f, 0.80f),
                    squareSize * 0.22f,
                    5
                );
            }
        }
    }

    private void AddSquareHighlight(
        int x,
        int y,
        Color color,
        int sortingOrder)
    {
        AddMarker(
            x,
            y,
            solidSprite,
            color,
            squareSize,
            sortingOrder
        );
    }

    private void AddMarker(
        int x,
        int y,
        Sprite sprite,
        Color color,
        float size,
        int sortingOrder)
    {
        GameObject marker = new GameObject("BoardMarker");

        marker.transform.SetParent(transform, false);

        marker.transform.position = new Vector3(
            GetSquarePosition(x, y).x,
            GetSquarePosition(x, y).y,
            -0.1f
        );

        marker.transform.localScale = Vector3.one * size;

        SpriteRenderer sr =
            marker.AddComponent<SpriteRenderer>();

        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;

        highlightObjects.Add(marker);
    }

    // =========================================================
    // 7. 程序生成基础Sprite
    // =========================================================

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

                bool visible = ring
                    ? distance < 0.48f && distance > 0.34f
                    : distance < 0.48f;

                texture.SetPixel(
                    x,
                    y,
                    visible ? Color.white : Color.clear
                );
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

    // =========================================================
    // 8. 测试界面
    // =========================================================

    private void OnGUI()
    {
        if (game == null)
            return;

        int fontSize = Mathf.Clamp(
            Screen.width / 22,
            16,
            28
        );

        GUIStyle statusStyle = new GUIStyle(GUI.skin.box);

        statusStyle.fontSize = fontSize;
        statusStyle.alignment = TextAnchor.MiddleCenter;

        GUI.Box(
            new Rect(10, 10, Screen.width - 20, 42),
            game.GetStatusText(),
            statusStyle
        );

        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button);

        buttonStyle.fontSize = fontSize;

        float gap = 8f;
        float buttonWidth = (Screen.width - 40f - gap * 2f) / 3f;

        float buttonY = 58f;
        float buttonHeight = 42f;

        if (GUI.Button(
            new Rect(12, buttonY, buttonWidth, buttonHeight),
            "Undo",
            buttonStyle))
        {
            UndoMove();
        }

        if (GUI.Button(
            new Rect(20 + buttonWidth, buttonY, buttonWidth, buttonHeight),
            "Restart",
            buttonStyle))
        {
            RestartGame();
        }

        GUI.enabled = game.CanClaimDraw();

        if (GUI.Button(
            new Rect(28 + buttonWidth * 2, buttonY, buttonWidth, buttonHeight),
            "Claim Draw",
            buttonStyle))
        {
            game.ClaimDraw();
            RefreshHighlights();
        }

        GUI.enabled = true;

        // 升变选择界面
        if (pendingPromotion.Count > 0)
        {
            DrawPromotionPanel(buttonStyle);
        }
    }

    private void DrawPromotionPanel(GUIStyle buttonStyle)
    {
        float panelWidth = Mathf.Min(
            Screen.width - 30f,
            500f
        );

        float panelHeight = 125f;

        float x = (Screen.width - panelWidth) / 2f;
        float y = Screen.height * 0.42f;

        GUI.Box(
            new Rect(x, y, panelWidth, panelHeight),
            "Choose promotion"
        );

        float gap = 6f;
        float buttonWidth = (panelWidth - 30f - gap * 3f) / 4f;

        for (int i = 0; i < pendingPromotion.Count; i++)
        {
            ChessMove move = pendingPromotion[i];

            string label = move.Promotion.ToString();

            float buttonX = x + 10f +
                i * (buttonWidth + gap);

            if (GUI.Button(
                new Rect(
                    buttonX,
                    y + 55f,
                    buttonWidth,
                    48f
                ),
                label,
                buttonStyle))
            {
                MakeMove(move);
                return;
            }
        }
    }
}
