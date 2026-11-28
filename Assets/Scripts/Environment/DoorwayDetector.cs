using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Haritadaki oda / koridor girişlerini (kapı ağızlarını) geometriye göre otomatik tespit eder.
/// Hem Editor aracı (DoorSystemSetup) hem de çalışma anı yedek kurucusu (AutoDoorBootstrap) aynı algoritmayı kullanır.
/// </summary>
public static class DoorwayDetector
{
    public struct DoorSpec
    {
        public Vector2Int startCell;
        public int width;
        public bool isVertical;
        public Vector3 worldCenter;
    }

    private struct Candidate
    {
        public Vector2Int startCell;
        public int width;
        public bool isVertical;
        public int axisPos;     // koridor yönündeki koordinat (yatay kapıda y, dikey kapıda x)
        public int spanStart;   // kapı genişliği başlangıcı (yatay kapıda x, dikey kapıda y)
        public int score;       // 3 karelik standart koridorlar ve temiz oda ağızları öncelikli
    }

    private const int MinStructuralWallSize = 20;
    private const int MinCorridorSpacing = 5;

    /// <summary>
    /// Verilen yürünebilirlik/duvar haritasından kapı konabilecek girişleri döndürür.
    /// blockedProps: üzerinde hurda yığını, varil veya birim bulunan kareler (üstüne kapı konmaz).
    /// </summary>
    public static List<DoorSpec> Detect(
        bool[,] walkable,
        bool[,] wall,
        bool[,] blockedProps,
        Vector3 gridOrigin,
        float cellSize,
        int minWidth = 2,
        int maxWidth = 4)
    {
        int w = walkable.GetLength(0);
        int h = walkable.GetLength(1);

        // 1) Sadece büyük yapısal duvarları işaretle; oda içindeki küçük siper kutusu adacıklarını (1x1..3x2) ele.
        bool[,] structuralWall = FindStructuralWalls(wall, w, h);

        List<Candidate> horizontal = new List<Candidate>();
        List<Candidate> vertical = new List<Candidate>();

        bool IsOpen(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && walkable[x, y];
        bool IsStructWall(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && structuralWall[x, y];
        bool IsPropBlocked(int x, int y) => blockedProps != null && x >= 0 && y >= 0 && x < w && y < h && blockedProps[x, y];

        // 2) Yatay kapılar (dikey koridorların oda ağzı — kuzey-güney geçişini keser)
        for (int y = 2; y < h - 2; y++)
        {
            for (int x = 1; x < w - 1; x++)
            {
                if (!IsOpen(x, y) || !IsStructWall(x - 1, y)) continue;

                int span = 0;
                while (x + span < w - 1 && IsOpen(x + span, y) && span <= maxWidth) span++;

                if (span < minWidth || span > maxWidth)
                {
                    x += Mathf.Max(0, span - 1);
                    continue;
                }
                if (!IsStructWall(x + span, y))
                {
                    x += span - 1;
                    continue;
                }

                // Kapı karelerinde prop/birim varsa atla; üst ve alt satır da tamamen yürünebilir olmalı.
                bool valid = true;
                for (int k = 0; k < span; k++)
                {
                    if (IsPropBlocked(x + k, y) || !IsOpen(x + k, y - 1) || !IsOpen(x + k, y + 1))
                    {
                        valid = false;
                        break;
                    }
                }
                if (!valid) { x += span - 1; continue; }

                bool opensUp = IsOpen(x - 1, y + 1) || IsOpen(x + span, y + 1);
                bool opensDown = IsOpen(x - 1, y - 1) || IsOpen(x + span, y - 1);
                bool walledUp = IsStructWall(x - 1, y + 1) && IsStructWall(x + span, y + 1);
                bool walledDown = IsStructWall(x - 1, y - 1) && IsStructWall(x + span, y - 1);

                // Ya bir taraf odaya açılıp diğer taraf koridor olarak devam etmeli, ya da iki taraf birden odaya açılmalı (ince duvar kapısı).
                bool corridorMouth = (opensUp && walledDown) || (opensDown && walledUp);
                bool thinWallDoor = opensUp && opensDown;
                if (corridorMouth || thinWallDoor)
                {
                    int score = (span == 3 ? 10 : 5) + (thinWallDoor ? 2 : 0);
                    horizontal.Add(new Candidate
                    {
                        startCell = new Vector2Int(x, y),
                        width = span,
                        isVertical = false,
                        axisPos = y,
                        spanStart = x,
                        score = score
                    });
                }

                x += span - 1;
            }
        }

        // 3) Dikey kapılar (yatay koridorların oda ağzı — doğu-batı geçişini keser)
        for (int x = 2; x < w - 2; x++)
        {
            for (int y = 1; y < h - 1; y++)
            {
                if (!IsOpen(x, y) || !IsStructWall(x, y - 1)) continue;

                int span = 0;
                while (y + span < h - 1 && IsOpen(x, y + span) && span <= maxWidth) span++;

                if (span < minWidth || span > maxWidth)
                {
                    y += Mathf.Max(0, span - 1);
                    continue;
                }
                if (!IsStructWall(x, y + span))
                {
                    y += span - 1;
                    continue;
                }

                bool valid = true;
                for (int k = 0; k < span; k++)
                {
                    if (IsPropBlocked(x, y + k) || !IsOpen(x - 1, y + k) || !IsOpen(x + 1, y + k))
                    {
                        valid = false;
                        break;
                    }
                }
                if (!valid) { y += span - 1; continue; }

                bool opensRight = IsOpen(x + 1, y - 1) || IsOpen(x + 1, y + span);
                bool opensLeft = IsOpen(x - 1, y - 1) || IsOpen(x - 1, y + span);
                bool walledRight = IsStructWall(x + 1, y - 1) && IsStructWall(x + 1, y + span);
                bool walledLeft = IsStructWall(x - 1, y - 1) && IsStructWall(x - 1, y + span);

                bool corridorMouth = (opensRight && walledLeft) || (opensLeft && walledRight);
                bool thinWallDoor = opensRight && opensLeft;
                if (corridorMouth || thinWallDoor)
                {
                    int score = (span == 3 ? 10 : 5) + (thinWallDoor ? 2 : 0);
                    vertical.Add(new Candidate
                    {
                        startCell = new Vector2Int(x, y),
                        width = span,
                        isVertical = true,
                        axisPos = x,
                        spanStart = y,
                        score = score
                    });
                }

                y += span - 1;
            }
        }

        // 4) Aynı koridorda birbirine çok yakın (kısa koridorun iki ucu gibi) kapıları ayıkla ve çakışmaları önle.
        List<Candidate> filteredH = FilterBySpacing(horizontal);
        List<Candidate> filteredV = FilterBySpacing(vertical);

        List<Candidate> combined = new List<Candidate>(filteredH.Count + filteredV.Count);
        combined.AddRange(filteredH);
        combined.AddRange(filteredV);
        combined.Sort((a, b) => b.score.CompareTo(a.score));

        HashSet<Vector2Int> usedCells = new HashSet<Vector2Int>();
        List<DoorSpec> result = new List<DoorSpec>();

        foreach (Candidate c in combined)
        {
            Vector2Int step = c.isVertical ? Vector2Int.up : Vector2Int.right;
            bool overlaps = false;
            for (int i = 0; i < c.width; i++)
            {
                Vector2Int cell = c.startCell + step * i;
                // Bitişik köşede dikey+yatay kapı üst üste binmesin
                if (usedCells.Contains(cell)) { overlaps = true; break; }
            }
            if (overlaps) continue;

            for (int i = 0; i < c.width; i++)
                usedCells.Add(c.startCell + step * i);

            Vector3 p0 = CellCenter(gridOrigin, cellSize, c.startCell);
            Vector3 p1 = CellCenter(gridOrigin, cellSize, c.startCell + step * (c.width - 1));

            result.Add(new DoorSpec
            {
                startCell = c.startCell,
                width = c.width,
                isVertical = c.isVertical,
                worldCenter = (p0 + p1) * 0.5f
            });
        }

        return result;
    }

    private static List<Candidate> FilterBySpacing(List<Candidate> list)
    {
        List<Candidate> kept = new List<Candidate>();
        foreach (Candidate c in list)
        {
            bool tooClose = false;
            for (int i = 0; i < kept.Count; i++)
            {
                Candidate other = kept[i];
                bool spanOverlaps = c.spanStart < other.spanStart + other.width
                                    && other.spanStart < c.spanStart + c.width;
                if (spanOverlaps && Mathf.Abs(c.axisPos - other.axisPos) < MinCorridorSpacing)
                {
                    tooClose = true;
                    break;
                }
            }
            if (!tooClose) kept.Add(c);
        }
        return kept;
    }

    private static bool[,] FindStructuralWalls(bool[,] wall, int w, int h)
    {
        bool[,] visited = new bool[w, h];
        bool[,] structural = new bool[w, h];
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        List<Vector2Int> component = new List<Vector2Int>();

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!wall[x, y] || visited[x, y]) continue;

                component.Clear();
                visited[x, y] = true;
                queue.Enqueue(new Vector2Int(x, y));

                while (queue.Count > 0)
                {
                    Vector2Int cur = queue.Dequeue();
                    component.Add(cur);

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cur.x + dx[d];
                        int ny = cur.y + dy[d];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        if (!wall[nx, ny] || visited[nx, ny]) continue;
                        visited[nx, ny] = true;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }
                }

                if (component.Count >= MinStructuralWallSize)
                {
                    for (int i = 0; i < component.Count; i++)
                        structural[component[i].x, component[i].y] = true;
                }
            }
        }

        return structural;
    }

    private static Vector3 CellCenter(Vector3 origin, float cellSize, Vector2Int cell)
    {
        return origin + new Vector3(cell.x * cellSize + cellSize * 0.5f, cell.y * cellSize + cellSize * 0.5f, 0f);
    }
}
