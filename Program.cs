using System.Text.Json;

try
{
    if (args.Length != 1)
        throw new ArgumentException("Pass one path to a JSON input file, such as sample.json.");
    string path = Path.GetFullPath(args[0]);
    using var data = JsonDocument.Parse(File.ReadAllText(path));
    Console.WriteLine(JsonSerializer.Serialize(
        Analyze(data.RootElement),
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or ArithmeticException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static string RequiredText(JsonElement item, string property)
{
    string? value = item.GetProperty(property).GetString();
    if (string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"{property} needs a value.");
    return value;
}

static object Analyze(JsonElement input)
{
    decimal edgeGap = Measure(input, "edgeClearanceMm");
    decimal sideGap = Measure(input, "pieceClearanceMm");
    decimal topGap = Measure(input, "topClearanceMm");
    var shelves = new Dictionary<string, (decimal Width, decimal Depth, decimal Height)>(StringComparer.Ordinal);
    foreach (var row in input.GetProperty("shelves").EnumerateArray())
    {
        var size = Size(row);
        if (!shelves.TryAdd(RequiredText(row, "id"), size))
            throw new ArgumentException("Shelf IDs must be unique.");
    }
    var pieces = new Dictionary<string, (decimal Width, decimal Depth, decimal Height)>(StringComparer.Ordinal);
    foreach (var row in input.GetProperty("pieces").EnumerateArray())
    {
        if (!pieces.TryAdd(RequiredText(row, "id"), Size(row)))
            throw new ArgumentException("Piece IDs must be unique.");
    }
    var placed = new HashSet<string>(StringComparer.Ordinal);
    var issues = new List<object>();
    var plan = new List<Placement>();
    foreach (var row in input.GetProperty("placements").EnumerateArray())
    {
        string shelfId = RequiredText(row, "shelf");
        string pieceId = RequiredText(row, "piece");
        if (!shelves.TryGetValue(shelfId, out var shelf) || !pieces.TryGetValue(pieceId, out var piece))
            throw new ArgumentException("Placements must reference a known shelf and piece.");
        if (!placed.Add(pieceId))
            throw new ArgumentException($"Piece {pieceId} was placed more than once.");
        int turns = row.GetProperty("quarterTurns").GetInt32();
        if (turns is < 0 or > 3)
            throw new ArgumentException("quarterTurns must be between 0 and 3.");
        decimal width = turns % 2 == 0 ? piece.Width : piece.Depth;
        decimal depth = turns % 2 == 0 ? piece.Depth : piece.Width;
        var placement = new Placement(shelfId, pieceId, Measure(row, "xMm", signed: true),
            Measure(row, "yMm", signed: true), width, depth, piece.Height);
        decimal nearestEdge = Math.Min(Math.Min(placement.XMm, placement.YMm),
            Math.Min(shelf.Width - placement.Right, shelf.Depth - placement.Back));
        if (nearestEdge < edgeGap)
            issues.Add(new { Kind = "shelf-edge", Shelf = shelfId, Piece = pieceId, MissingMm = edgeGap - nearestEdge });
        decimal overhead = shelf.Height - piece.Height;
        if (overhead < topGap)
            issues.Add(new { Kind = "overhead", Shelf = shelfId, Piece = pieceId, MissingMm = topGap - overhead });
        plan.Add(placement);
    }

    foreach (var group in plan.GroupBy(item => item.Shelf, StringComparer.Ordinal))
    {
        Placement[] entries = group.ToArray();
        for (int i = 0; i < entries.Length; i++)
        {
            for (int j = i + 1; j < entries.Length; j++)
            {
                var a = entries[i];
                var b = entries[j];
                decimal horizontal = Math.Max(a.XMm, b.XMm) - Math.Min(a.Right, b.Right);
                decimal vertical = Math.Max(a.YMm, b.YMm) - Math.Min(a.Back, b.Back);
                bool overlaps = horizontal < 0 && vertical < 0;
                decimal dx = Math.Max(0, horizontal);
                decimal dy = Math.Max(0, vertical);
                if (overlaps || dx * dx + dy * dy < sideGap * sideGap)
                {
                    issues.Add(new
                    {
                        Kind = overlaps ? "footprint-overlap" : "piece-gap", Shelf = a.Shelf, Piece = a.Piece,
                        OtherPiece = b.Piece, ActualGapMm = Math.Round(Math.Sqrt((double)(dx * dx + dy * dy)), 3),
                        RequiredGapMm = sideGap
                    });
                }
            }
        }
    }
    return new { ShelfCount = shelves.Count, PlacedPieces = plan.Count, IssueCount = issues.Count,
        UnplacedPieces = pieces.Keys.Where(id => !placed.Contains(id)).Order(StringComparer.Ordinal).ToArray(),
        Issues = issues, Plan = plan };
}

static (decimal Width, decimal Depth, decimal Height) Size(JsonElement row) =>
    (Measure(row, "widthMm", positive: true), Measure(row, "depthMm", positive: true),
     Measure(row, "heightMm", positive: true));

static decimal Measure(JsonElement row, string property, bool positive = false, bool signed = false)
{
    decimal value = row.GetProperty(property).GetDecimal();
    if (value < (signed ? -1_000_000m : 0m) || value > 1_000_000m || (positive && value == 0))
        throw new ArgumentException($"{property} is outside its permitted range.");
    return value;
}

sealed record Placement(string Shelf, string Piece, decimal XMm, decimal YMm, decimal WidthMm, decimal DepthMm, decimal HeightMm)
{
    public decimal Right => XMm + WidthMm;
    public decimal Back => YMm + DepthMm;
}
