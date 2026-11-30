
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum ChessColor
{
    White,
    Black
}

public enum ChessPieceType
{
    None,
    Pawn,
    Knight,
    Bishop,
    Rook,
    Queen,
    King
}

public enum ChessGameResult
{
    Ongoing,
    WhiteWin,
    BlackWin,
    Draw
}

[Serializable]
public struct ChessPiece
{
    public ChessPieceType Type;
    public ChessColor Color;

    public bool IsEmpty
    {
        get { return Type == ChessPieceType.None; }
    }

    public ChessPiece(ChessPieceType type, ChessColor color)
    {
        Type = type;
        Color = color;
    }

    public static ChessPiece Empty
    {
        get { return new ChessPiece(ChessPieceType.None, ChessColor.White); }
    }
}

public struct ChessMove
{
    public int FromX;
    public int FromY;
    public int ToX;
    public int ToY;

    public ChessPieceType Promotion;
    public bool IsEnPassant;
    public bool IsCastle;

    public ChessMove(
        int fromX,
        int fromY,
        int toX,
        int toY,
        ChessPieceType promotion = ChessPieceType.None,
        bool isEnPassant = false,
        bool isCastle = false)
    {
        FromX = fromX;
        FromY = fromY;
        ToX = toX;
        ToY = toY;
        Promotion = promotion;
        IsEnPassant = isEnPassant;
        IsCastle = isCastle;
    }
}

public sealed class ChessGame
{
    private ChessPiece[,] board = new ChessPiece[8, 8];

    public ChessColor Turn { get; private set; }

    public int FullMoveNumber { get; private set; }

    private int halfMoveClock;

    // 王车易位权利
    private bool whiteKingSide;
    private bool whiteQueenSide;
    private bool blackKingSide;
    private bool blackQueenSide;

    // 吃过路兵目标格
    private bool hasEnPassant;
    private Vector2Int enPassantSquare;

    // 悔棋状态
    private readonly List<Snapshot> undoStack = new List<Snapshot>();

    // 重复局面统计
    private readonly Dictionary<string, int> repetitionCounts =
        new Dictionary<string, int>();

    private bool drawClaimed;

    private static readonly Vector2Int[] KnightOffsets =
    {
        new Vector2Int(1, 2),
        new Vector2Int(2, 1),
        new Vector2Int(2, -1),
        new Vector2Int(1, -2),
        new Vector2Int(-1, -2),
        new Vector2Int(-2, -1),
        new Vector2Int(-2, 1),
        new Vector2Int(-1, 2)
    };

    private static readonly Vector2Int[] RookDirections =
    {
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
        new Vector2Int(0, 1),
        new Vector2Int(0, -1)
    };

    private static readonly Vector2Int[] BishopDirections =
    {
        new Vector2Int(1, 1),
        new Vector2Int(1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(-1, -1)
    };

    private sealed class Snapshot
    {
        public ChessPiece[,] Board;
        public ChessColor Turn;

        public bool WhiteKingSide;
        public bool WhiteQueenSide;
        public bool BlackKingSide;
        public bool BlackQueenSide;

        public bool HasEnPassant;
        public Vector2Int EnPassantSquare;

        public int HalfMoveClock;
        public int FullMoveNumber;
    }

    public ChessGame()
    {
        Restart();
    }

    private static ChessColor Opposite(ChessColor color)
    {
        return color == ChessColor.White
            ? ChessColor.Black
            : ChessColor.White;
    }

    private static bool Inside(int x, int y)
    {
        return x >= 0 && x < 8 && y >= 0 && y < 8;
    }

    public ChessPiece GetPiece(int x, int y)
    {
        if (!Inside(x, y))
            return ChessPiece.Empty;

        return board[x, y];
    }

    // =========================================================
    // 1. 初始化棋盘
    // =========================================================

    public void Restart()
    {
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                board[x, y] = ChessPiece.Empty;
            }
        }

        ChessPieceType[] backRow =
        {
            ChessPieceType.Rook,
            ChessPieceType.Knight,
            ChessPieceType.Bishop,
            ChessPieceType.Queen,
            ChessPieceType.King,
            ChessPieceType.Bishop,
            ChessPieceType.Knight,
            ChessPieceType.Rook
        };

        for (int x = 0; x < 8; x++)
        {
            board[x, 0] = new ChessPiece(backRow[x], ChessColor.White);
            board[x, 1] = new ChessPiece(ChessPieceType.Pawn, ChessColor.White);

            board[x, 7] = new ChessPiece(backRow[x], ChessColor.Black);
            board[x, 6] = new ChessPiece(ChessPieceType.Pawn, ChessColor.Black);
        }

        Turn = ChessColor.White;

        whiteKingSide = true;
        whiteQueenSide = true;
        blackKingSide = true;
        blackQueenSide = true;

        hasEnPassant = false;
        enPassantSquare = new Vector2Int(-1, -1);

        halfMoveClock = 0;
        FullMoveNumber = 1;

        undoStack.Clear();
        repetitionCounts.Clear();

        drawClaimed = false;

        AddCurrentPosition();
    }

    // =========================================================
    // 2. 获取合法移动
    // =========================================================

    public List<ChessMove> GetLegalMovesForCurrentTurn()
    {
        return GenerateLegalMoves();
    }

    public List<ChessMove> GetLegalMovesFrom(int x, int y)
    {
        List<ChessMove> result = new List<ChessMove>();

        foreach (ChessMove move in GenerateLegalMoves())
        {
            if (move.FromX == x && move.FromY == y)
                result.Add(move);
        }

        return result;
    }

    public List<ChessMove> GetLegalMovesFromTo(
        int fromX,
        int fromY,
        int toX,
        int toY)
    {
        List<ChessMove> result = new List<ChessMove>();

        foreach (ChessMove move in GenerateLegalMoves())
        {
            if (move.FromX == fromX &&
                move.FromY == fromY &&
                move.ToX == toX &&
                move.ToY == toY)
            {
                result.Add(move);
            }
        }

        return result;
    }

    private List<ChessMove> GenerateLegalMoves()
    {
        List<ChessMove> pseudoMoves = GeneratePseudoLegalMoves();
        List<ChessMove> legalMoves = new List<ChessMove>();

        ChessColor movingColor = Turn;

        foreach (ChessMove move in pseudoMoves)
        {
            ChessPiece[,] testBoard = CloneBoard(board);

            ApplyMoveToBoard(testBoard, move);

            if (!IsInCheck(testBoard, movingColor))
                legalMoves.Add(move);
        }

        return legalMoves;
    }

    // =========================================================
    // 3. 生成所有初步移动
    // =========================================================

    private List<ChessMove> GeneratePseudoLegalMoves()
    {
        List<ChessMove> moves = new List<ChessMove>();

        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                ChessPiece piece = board[x, y];

                if (piece.IsEmpty || piece.Color != Turn)
                    continue;

                switch (piece.Type)
                {
                    case ChessPieceType.Pawn:
                        GeneratePawnMoves(x, y, piece.Color, moves);
                        break;

                    case ChessPieceType.Knight:
                        GenerateKnightMoves(x, y, piece.Color, moves);
                        break;

                    case ChessPieceType.Bishop:
                        GenerateSlidingMoves(
                            x, y, piece.Color, BishopDirections, moves);
                        break;

                    case ChessPieceType.Rook:
                        GenerateSlidingMoves(
                            x, y, piece.Color, RookDirections, moves);
                        break;

                    case ChessPieceType.Queen:
                        GenerateSlidingMoves(
                            x, y, piece.Color, RookDirections, moves);

                        GenerateSlidingMoves(
                            x, y, piece.Color, BishopDirections, moves);
                        break;

                    case ChessPieceType.King:
                        GenerateKingMoves(x, y, piece.Color, moves);
                        break;
                }
            }
        }

        return moves;
    }

    // =========================================================
    // 4. 兵
    // =========================================================

    private void GeneratePawnMoves(
        int x,
        int y,
        ChessColor color,
        List<ChessMove> moves)
    {
        int direction = color == ChessColor.White ? 1 : -1;

        int startRank = color == ChessColor.White ? 1 : 6;

        int nextY = y + direction;

        // 前进一步
        if (Inside(x, nextY) && board[x, nextY].IsEmpty)
        {
            AddPawnMove(x, y, x, nextY, moves);

            // 初始位置可以前进两格
            int doubleY = y + direction * 2;

            if (y == startRank && board[x, doubleY].IsEmpty)
            {
                moves.Add(new ChessMove(x, y, x, doubleY));
            }
        }

        // 斜向吃子
        for (int dx = -1; dx <= 1; dx += 2)
        {
            int targetX = x + dx;
            int targetY = y + direction;

            if (!Inside(targetX, targetY))
                continue;

            ChessPiece target = board[targetX, targetY];

            if (!target.IsEmpty &&
                target.Color != color &&
                target.Type != ChessPieceType.King)
            {
                AddPawnMove(x, y, targetX, targetY, moves);
            }

            // 吃过路兵
            if (hasEnPassant &&
                enPassantSquare.x == targetX &&
                enPassantSquare.y == targetY)
            {
                ChessPiece epPawn = board[targetX, y];

                if (epPawn.Type == ChessPieceType.Pawn &&
                    epPawn.Color != color)
                {
                    moves.Add(new ChessMove(
                        x, y, targetX, targetY,
                        ChessPieceType.None,
                        true,
                        false));
                }
            }
        }
    }

    private void AddPawnMove(
        int fromX,
        int fromY,
        int toX,
        int toY,
        List<ChessMove> moves)
    {
        if (toY == 0 || toY == 7)
        {
            moves.Add(new ChessMove(
                fromX, fromY, toX, toY, ChessPieceType.Queen));

            moves.Add(new ChessMove(
                fromX, fromY, toX, toY, ChessPieceType.Rook));

            moves.Add(new ChessMove(
                fromX, fromY, toX, toY, ChessPieceType.Bishop));

            moves.Add(new ChessMove(
                fromX, fromY, toX, toY, ChessPieceType.Knight));
        }
        else
        {
            moves.Add(new ChessMove(fromX, fromY, toX, toY));
        }
    }

    // =========================================================
    // 5. 马
    // =========================================================

    private void GenerateKnightMoves(
        int x,
        int y,
        ChessColor color,
        List<ChessMove> moves)
    {
        foreach (Vector2Int offset in KnightOffsets)
        {
            AddStepMove(
                x, y,
                x + offset.x,
                y + offset.y,
                color,
                moves);
        }
    }

    // =========================================================
    // 6. 象、车、后
    // =========================================================

    private void GenerateSlidingMoves(
        int x,
        int y,
        ChessColor color,
        Vector2Int[] directions,
        List<ChessMove> moves)
    {
        foreach (Vector2Int direction in directions)
        {
            int targetX = x + direction.x;
            int targetY = y + direction.y;

            while (Inside(targetX, targetY))
            {
                ChessPiece target = board[targetX, targetY];

                if (target.IsEmpty)
                {
                    moves.Add(new ChessMove(
                        x, y, targetX, targetY));
                }
                else
                {
                    if (target.Color != color &&
                        target.Type != ChessPieceType.King)
                    {
                        moves.Add(new ChessMove(
                            x, y, targetX, targetY));
                    }

                    break;
                }

                targetX += direction.x;
                targetY += direction.y;
            }
        }
    }

    // =========================================================
    // 7. 王
    // =========================================================

    private void GenerateKingMoves(
        int x,
        int y,
        ChessColor color,
        List<ChessMove> moves)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0)
                    continue;

                AddStepMove(
                    x, y,
                    x + dx,
                    y + dy,
                    color,
                    moves);
            }
        }

        GenerateCastlingMoves(x, y, color, moves);
    }

    private void GenerateCastlingMoves(
        int x,
        int y,
        ChessColor color,
        List<ChessMove> moves)
    {
        int homeY = color == ChessColor.White ? 0 : 7;

        if (x != 4 || y != homeY)
            return;

        if (IsInCheck(board, color))
            return;

        ChessColor enemy = Opposite(color);

        bool kingSide = color == ChessColor.White
            ? whiteKingSide
            : blackKingSide;

        bool queenSide = color == ChessColor.White
            ? whiteQueenSide
            : blackQueenSide;

        // 王翼易位：王 e -> g，车 h -> f
        if (kingSide)
        {
            ChessPiece rook = board[7, homeY];

            if (rook.Type == ChessPieceType.Rook &&
                rook.Color == color &&
                board[5, homeY].IsEmpty &&
                board[6, homeY].IsEmpty &&
                !IsSquareAttacked(board, 5, homeY, enemy) &&
                !IsSquareAttacked(board, 6, homeY, enemy))
            {
                moves.Add(new ChessMove(
                    4, homeY, 6, homeY,
                    ChessPieceType.None, false, true));
            }
        }

        // 后翼易位：王 e -> c，车 a -> d
        if (queenSide)
        {
            ChessPiece rook = board[0, homeY];

            if (rook.Type == ChessPieceType.Rook &&
                rook.Color == color &&
                board[1, homeY].IsEmpty &&
                board[2, homeY].IsEmpty &&
                board[3, homeY].IsEmpty &&
                !IsSquareAttacked(board, 3, homeY, enemy) &&
                !IsSquareAttacked(board, 2, homeY, enemy))
            {
                moves.Add(new ChessMove(
                    4, homeY, 2, homeY,
                    ChessPieceType.None, false, true));
            }
        }
    }

    private void AddStepMove(
        int fromX,
        int fromY,
        int toX,
        int toY,
        ChessColor color,
        List<ChessMove> moves)
    {
        if (!Inside(toX, toY))
            return;

        ChessPiece target = board[toX, toY];

        if (target.IsEmpty ||
            (target.Color != color &&
             target.Type != ChessPieceType.King))
        {
            moves.Add(new ChessMove(
                fromX, fromY, toX, toY));
        }
    }

    // =========================================================
    // 8. 检查某个格子是否受到攻击
    // =========================================================

    private static bool IsSquareAttacked(
        ChessPiece[,] position,
        int targetX,
        int targetY,
        ChessColor byColor)
    {
        // 兵的攻击
        int pawnSourceY = targetY +
            (byColor == ChessColor.White ? -1 : 1);

        for (int dx = -1; dx <= 1; dx += 2)
        {
            int sx = targetX + dx;

            if (Inside(sx, pawnSourceY))
            {
                ChessPiece p = position[sx, pawnSourceY];

                if (p.Type == ChessPieceType.Pawn &&
                    p.Color == byColor)
                    return true;
            }
        }

        // 马的攻击
        foreach (Vector2Int offset in KnightOffsets)
        {
            int sx = targetX + offset.x;
            int sy = targetY + offset.y;

            if (!Inside(sx, sy))
                continue;

            ChessPiece p = position[sx, sy];

            if (p.Type == ChessPieceType.Knight &&
                p.Color == byColor)
                return true;
        }

        // 王的攻击
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0)
                    continue;

                int sx = targetX + dx;
                int sy = targetY + dy;

                if (!Inside(sx, sy))
                    continue;

                ChessPiece p = position[sx, sy];

                if (p.Type == ChessPieceType.King &&
                    p.Color == byColor)
                    return true;
            }
        }

        // 车和后的攻击
        foreach (Vector2Int dir in RookDirections)
        {
            int sx = targetX + dir.x;
            int sy = targetY + dir.y;

            while (Inside(sx, sy))
            {
                ChessPiece p = position[sx, sy];

                if (!p.IsEmpty)
                {
                    if (p.Color == byColor &&
                        (p.Type == ChessPieceType.Rook ||
                         p.Type == ChessPieceType.Queen))
                        return true;

                    break;
                }

                sx += dir.x;
                sy += dir.y;
            }
        }

        // 象和后的攻击
        foreach (Vector2Int dir in BishopDirections)
        {
            int sx = targetX + dir.x;
            int sy = targetY + dir.y;

            while (Inside(sx, sy))
            {
                ChessPiece p = position[sx, sy];

                if (!p.IsEmpty)
                {
                    if (p.Color == byColor &&
                        (p.Type == ChessPieceType.Bishop ||
                         p.Type == ChessPieceType.Queen))
                        return true;

                    break;
                }

                sx += dir.x;
                sy += dir.y;
            }
        }

        return false;
    }

    private static Vector2Int FindKing(
        ChessPiece[,] position,
        ChessColor color)
    {
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                ChessPiece p = position[x, y];

                if (p.Type == ChessPieceType.King &&
                    p.Color == color)
                    return new Vector2Int(x, y);
            }
        }

        return new Vector2Int(-1, -1);
    }

    private static bool IsInCheck(
        ChessPiece[,] position,
        ChessColor color)
    {
        Vector2Int king = FindKing(position, color);

        if (king.x < 0)
            return true;

        return IsSquareAttacked(
            position,
            king.x,
            king.y,
            Opposite(color));
    }

    public bool IsInCheck(ChessColor color)
    {
        return IsInCheck(board, color);
    }

    // =========================================================
    // 9. 执行移动
    // =========================================================

    public bool TryMakeMove(ChessMove request)
    {
        if (GetGameResult() != ChessGameResult.Ongoing)
            return false;

        List<ChessMove> legalMoves = GenerateLegalMoves();

        ChessMove chosen = default;
        bool found = false;

        foreach (ChessMove candidate in legalMoves)
        {
            if (candidate.FromX != request.FromX ||
                candidate.FromY != request.FromY ||
                candidate.ToX != request.ToX ||
                candidate.ToY != request.ToY)
                continue;

            if (request.Promotion == ChessPieceType.None)
            {
                if (candidate.Promotion == ChessPieceType.None)
                {
                    chosen = candidate;
                    found = true;
                    break;
                }

                // 未指定升变时默认选择后
                if (candidate.Promotion == ChessPieceType.Queen)
                {
                    chosen = candidate;
                    found = true;
                }
            }
            else if (candidate.Promotion == request.Promotion)
            {
                chosen = candidate;
                found = true;
                break;
            }
        }

        if (!found)
            return false;

        undoStack.Add(CaptureSnapshot());

        ChessPiece movingPiece = board[chosen.FromX, chosen.FromY];

        ChessPiece capturedPiece = chosen.IsEnPassant
            ? board[chosen.ToX, chosen.FromY]
            : board[chosen.ToX, chosen.ToY];

        UpdateCastlingRights(
            movingPiece,
            chosen.FromX,
            chosen.FromY,
            capturedPiece,
            chosen.ToX,
            chosen.ToY);

        ApplyMoveToBoard(board, chosen);

        // 更新吃过路兵目标格
        hasEnPassant = false;

        if (movingPiece.Type == ChessPieceType.Pawn &&
            Math.Abs(chosen.ToY - chosen.FromY) == 2)
        {
            hasEnPassant = true;

            enPassantSquare = new Vector2Int(
                chosen.FromX,
                (chosen.FromY + chosen.ToY) / 2);
        }

        // 更新五十步规则计数
        if (movingPiece.Type == ChessPieceType.Pawn ||
            !capturedPiece.IsEmpty)
        {
            halfMoveClock = 0;
        }
        else
        {
            halfMoveClock++;
        }

        if (movingPiece.Color == ChessColor.Black)
            FullMoveNumber++;

        Turn = Opposite(Turn);

        drawClaimed = false;

        AddCurrentPosition();

        return true;
    }

    private static void ApplyMoveToBoard(
        ChessPiece[,] position,
        ChessMove move)
    {
        ChessPiece movingPiece =
            position[move.FromX, move.FromY];

        position[move.FromX, move.FromY] = ChessPiece.Empty;

        // 吃过路兵：移除被吃的兵
        if (move.IsEnPassant)
        {
            position[move.ToX, move.FromY] = ChessPiece.Empty;
        }

        // 王车易位：同时移动车
        if (move.IsCastle)
        {
            int rookFromX = move.ToX > move.FromX ? 7 : 0;
            int rookToX = move.ToX > move.FromX ? 5 : 3;

            position[rookToX, move.ToY] =
                position[rookFromX, move.ToY];

            position[rookFromX, move.ToY] =
                ChessPiece.Empty;
        }

        // 兵升变
        if (move.Promotion != ChessPieceType.None)
        {
            position[move.ToX, move.ToY] =
                new ChessPiece(move.Promotion, movingPiece.Color);
        }
        else
        {
            position[move.ToX, move.ToY] = movingPiece;
        }
    }

    private void UpdateCastlingRights(
        ChessPiece moving,
        int fromX,
        int fromY,
        ChessPiece captured,
        int toX,
        int toY)
    {
        if (moving.Type == ChessPieceType.King)
        {
            if (moving.Color == ChessColor.White)
            {
                whiteKingSide = false;
                whiteQueenSide = false;
            }
            else
            {
                blackKingSide = false;
                blackQueenSide = false;
            }
        }

        if (moving.Type == ChessPieceType.Rook)
        {
            RevokeRookRight(moving.Color, fromX, fromY);
        }

        if (captured.Type == ChessPieceType.Rook)
        {
            RevokeRookRight(captured.Color, toX, toY);
        }
    }

    private void RevokeRookRight(
        ChessColor color,
        int x,
        int y)
    {
        if (color == ChessColor.White && y == 0)
        {
            if (x == 0) whiteQueenSide = false;
            if (x == 7) whiteKingSide = false;
        }

        if (color == ChessColor.Black && y == 7)
        {
            if (x == 0) blackQueenSide = false;
            if (x == 7) blackKingSide = false;
        }
    }

    // =========================================================
    // 10. 悔棋
    // =========================================================

    private Snapshot CaptureSnapshot()
    {
        return new Snapshot
        {
            Board = CloneBoard(board),
            Turn = Turn,

            WhiteKingSide = whiteKingSide,
            WhiteQueenSide = whiteQueenSide,
            BlackKingSide = blackKingSide,
            BlackQueenSide = blackQueenSide,

            HasEnPassant = hasEnPassant,
            EnPassantSquare = enPassantSquare,

            HalfMoveClock = halfMoveClock,
            FullMoveNumber = FullMoveNumber
        };
    }

    private void RestoreSnapshot(Snapshot s)
    {
        board = CloneBoard(s.Board);
        Turn = s.Turn;

        whiteKingSide = s.WhiteKingSide;
        whiteQueenSide = s.WhiteQueenSide;
        blackKingSide = s.BlackKingSide;
        blackQueenSide = s.BlackQueenSide;

        hasEnPassant = s.HasEnPassant;
        enPassantSquare = s.EnPassantSquare;

        halfMoveClock = s.HalfMoveClock;
        FullMoveNumber = s.FullMoveNumber;

        drawClaimed = false;
    }

    private static ChessPiece[,] CloneBoard(ChessPiece[,] source)
    {
        ChessPiece[,] copy = new ChessPiece[8, 8];

        Array.Copy(source, copy, source.Length);

        return copy;
    }

    public bool TryUndo()
    {
        if (drawClaimed)
        {
            drawClaimed = false;
            return false;
        }

        if (undoStack.Count == 0)
            return false;

        RemoveCurrentPosition();

        Snapshot snapshot = undoStack[undoStack.Count - 1];

        undoStack.RemoveAt(undoStack.Count - 1);

        RestoreSnapshot(snapshot);

        return true;
    }

    // =========================================================
    // 11. 重复局面统计
    // =========================================================

    private string GetPositionKey()
    {
        StringBuilder sb = new StringBuilder(100);

        for (int y = 7; y >= 0; y--)
        {
            for (int x = 0; x < 8; x++)
            {
                ChessPiece p = board[x, y];

                char c = '.';

                switch (p.Type)
                {
                    case ChessPieceType.Pawn: c = 'p'; break;
                    case ChessPieceType.Knight: c = 'n'; break;
                    case ChessPieceType.Bishop: c = 'b'; break;
                    case ChessPieceType.Rook: c = 'r'; break;
                    case ChessPieceType.Queen: c = 'q'; break;
                    case ChessPieceType.King: c = 'k'; break;
                }

                if (p.Color == ChessColor.White)
                    c = char.ToUpperInvariant(c);

                sb.Append(c);
            }
        }

        sb.Append(Turn == ChessColor.White ? 'w' : 'b');

        sb.Append(whiteKingSide ? 'K' : '-');
        sb.Append(whiteQueenSide ? 'Q' : '-');
        sb.Append(blackKingSide ? 'k' : '-');
        sb.Append(blackQueenSide ? 'q' : '-');

        if (hasEnPassant)
        {
            sb.Append((char)('a' + enPassantSquare.x));
            sb.Append(enPassantSquare.y + 1);
        }
        else
        {
            sb.Append('-');
        }

        return sb.ToString();
    }

    private void AddCurrentPosition()
    {
        string key = GetPositionKey();

        if (!repetitionCounts.ContainsKey(key))
            repetitionCounts[key] = 0;

        repetitionCounts[key]++;
    }

    private void RemoveCurrentPosition()
    {
        string key = GetPositionKey();

        if (!repetitionCounts.ContainsKey(key))
            return;

        repetitionCounts[key]--;

        if (repetitionCounts[key] <= 0)
            repetitionCounts.Remove(key);
    }

    private int GetCurrentRepetitionCount()
    {
        string key = GetPositionKey();

        return repetitionCounts.TryGetValue(key, out int count)
            ? count
            : 0;
    }

    // =========================================================
    // 12. 不足以将死的棋子判断
    // =========================================================

    private bool HasInsufficientMaterial()
    {
        int count = 0;
        int bishopSquareColor = -1;
        bool onlyBishops = true;

        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                ChessPiece p = board[x, y];

                if (p.IsEmpty || p.Type == ChessPieceType.King)
                    continue;

                count++;

                if (p.Type == ChessPieceType.Knight)
                {
                    onlyBishops = false;
                }
                else if (p.Type == ChessPieceType.Bishop)
                {
                    int squareColor = (x + y) % 2;

                    if (bishopSquareColor == -1)
                        bishopSquareColor = squareColor;
                    else if (bishopSquareColor != squareColor)
                        onlyBishops = false;
                }
                else
                {
                    onlyBishops = false;
                }
            }
        }

        if (count == 0)
            return true;

        if (count == 1)
        {
            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 8; y++)
                {
                    ChessPiece p = board[x, y];

                    if (p.Type == ChessPieceType.Bishop ||
                        p.Type == ChessPieceType.Knight)
                        return true;
                }
            }
        }

        return onlyBishops && bishopSquareColor != -1;
    }

    // =========================================================
    // 13. 胜负和棋判断
    // =========================================================

    public ChessGameResult GetGameResult()
    {
        if (drawClaimed)
            return ChessGameResult.Draw;

        List<ChessMove> moves = GenerateLegalMoves();

        if (moves.Count == 0)
        {
            if (IsInCheck(board, Turn))
            {
                return Turn == ChessColor.White
                    ? ChessGameResult.BlackWin
                    : ChessGameResult.WhiteWin;
            }

            return ChessGameResult.Draw;
        }

        if (HasInsufficientMaterial())
            return ChessGameResult.Draw;

        // 75步规则
        if (halfMoveClock >= 150)
            return ChessGameResult.Draw;

        // 五次重复局面
        if (GetCurrentRepetitionCount() >= 5)
            return ChessGameResult.Draw;

        return ChessGameResult.Ongoing;
    }

    // 三次重复局面或五十步规则可以申请和棋
    public bool CanClaimDraw()
    {
        if (GetGameResult() != ChessGameResult.Ongoing)
            return false;

        return halfMoveClock >= 100 ||
               GetCurrentRepetitionCount() >= 3;
    }

    public bool ClaimDraw()
    {
        if (!CanClaimDraw())
            return false;

        drawClaimed = true;

        return true;
    }

    public string GetStatusText()
    {
        ChessGameResult result = GetGameResult();

        if (result == ChessGameResult.WhiteWin)
            return "Checkmate! White wins.";

        if (result == ChessGameResult.BlackWin)
            return "Checkmate! Black wins.";

        if (result == ChessGameResult.Draw)
        {
            if (drawClaimed)
                return "Draw claimed.";

            if (GenerateLegalMoves().Count == 0)
                return "Draw: Stalemate.";

            if (HasInsufficientMaterial())
                return "Draw: Insufficient material.";

            if (halfMoveClock >= 150)
                return "Draw: 75-move rule.";

            return "Draw: Fivefold repetition.";
        }

        string status = Turn == ChessColor.White
            ? "White to move."
            : "Black to move.";

        if (IsInCheck(Turn))
            status += " CHECK!";

        if (CanClaimDraw())
            status += " Draw can be claimed.";

        return status;
    }
}
