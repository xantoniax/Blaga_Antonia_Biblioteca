// Biblioteca.Experiment
using System.Globalization;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;

const string DataFile = "book-ratings.csv";
const int TopN = 5;              
const int LikedMin = 4;         
const int TestReaderCount = 135; 
int[] knownCounts = [0, 1, 2, 3, 5, 8, 10, 12, 15];   

(string Name, int Threshold)[] configs =
[
    ("C1: R1 (cele mai populare) pentru toti", int.MaxValue),
    ("C2: MatrixFactorization de la >= 3 evaluari, altfel R1", 3),
    ("C3: MatrixFactorization de la >= 10 evaluari, altfel R1", 10),
];


var all = File.ReadLines(DataFile).Skip(1)
    .Where(l => !string.IsNullOrWhiteSpace(l))
    .Select(l => l.Split(','))
    .Select(p => new BookRating
    {
        UserId = float.Parse(p[0], CultureInfo.InvariantCulture),
        BookId = float.Parse(p[1], CultureInfo.InvariantCulture),
        Rating = float.Parse(p[2], CultureInfo.InvariantCulture)
    })
    .ToList();

var allBooks = all.Select(r => (int)r.BookId).Distinct().OrderBy(b => b).ToList();
var readers = all.Select(r => (int)r.UserId).Distinct().OrderBy(u => u).ToList();
Console.WriteLine($"Date: {all.Count} evaluari, {readers.Count} cititori, {allBooks.Count} carti.");


var rnd = new Random(1);
var testReaders = readers.OrderBy(_ => rnd.Next()).Take(TestReaderCount).ToList();
var testSet = testReaders.ToHashSet();

var train = new List<BookRating>();
var known = new Dictionary<int, List<BookRating>>();
var hidden = new Dictionary<int, List<BookRating>>();
var knownCount = new Dictionary<int, int>();

foreach (var g in all.GroupBy(r => (int)r.UserId))
{
    if (!testSet.Contains(g.Key)) { train.AddRange(g); continue; }

    int n = knownCounts[testReaders.IndexOf(g.Key) % knownCounts.Length];
    var r2 = new Random(g.Key);
    var shuffled = g.OrderBy(_ => r2.Next()).ToList();

    known[g.Key] = shuffled.Take(n).ToList();
    hidden[g.Key] = shuffled.Skip(n).ToList();
    knownCount[g.Key] = n;
    train.AddRange(known[g.Key]);
}


var popularity = train.GroupBy(r => (int)r.BookId).ToDictionary(g => g.Key, g => g.Count());

var ml = new MLContext(seed: 1);
IDataView data = ml.Data.LoadFromEnumerable(train);

var options = new MatrixFactorizationTrainer.Options
{
    MatrixColumnIndexColumnName = "UserKey",
    MatrixRowIndexColumnName = "BookKey",
    LabelColumnName = "Label",
    NumberOfIterations = 20,
    ApproximationRank = 16
};

var pipeline = ml.Transforms.Conversion.MapValueToKey("UserKey", "UserId")
    .Append(ml.Transforms.Conversion.MapValueToKey("BookKey", "BookId"))
    .Append(ml.Recommendation().Trainers.MatrixFactorization(options));

Console.WriteLine("Antrenez modelul...");
ITransformer model = pipeline.Fit(data);
var engine = ml.Model.CreatePredictionEngine<BookRating, BookRatingPrediction>(model);


Console.WriteLine();
Console.WriteLine("Evaluari cunoscute | cititori | precizie@5 R1 | precizie@5 model | castiga");
Console.WriteLine("-------------------+----------+---------------+------------------+--------");
foreach (var n in knownCounts)
{
    var group = testReaders.Where(r => knownCount[r] == n).ToList();
    double pR1 = group.Average(r => Precision(RecPopular(r), r));

    if (n == 0)
    {
        Console.WriteLine($"{n,18} | {group.Count,8} | {pR1,13:0.000} | {"n/a",16} | R1 (modelul nu cunoaste cititorul)");
        continue;
    }

    double pMf = group.Average(r => Precision(RecModel(r) ?? RecPopular(r), r));
    string winner = pMf > pR1 ? "model" : (pMf < pR1 ? "R1" : "egal");
    Console.WriteLine($"{n,18} | {group.Count,8} | {pR1,13:0.000} | {pMf,16:0.000} | {winner}");
}


Console.WriteLine();
Console.WriteLine($"Rezultatele configuratiilor ({testReaders.Count} cititori de test, precizie@{TopN}):");
foreach (var (name, threshold) in configs)
{
    double p = testReaders.Average(r =>
    {
        var recs = knownCount[r] >= threshold ? (RecModel(r) ?? RecPopular(r)) : RecPopular(r);
        return Precision(recs, r);
    });
    Console.WriteLine($"{name}: precizie@{TopN} = {p:0.000}");
}

List<int> RecPopular(int reader)
{
    var seen = known[reader].Select(x => (int)x.BookId).ToHashSet();
    return allBooks.Where(b => !seen.Contains(b))
        .OrderByDescending(b => popularity.GetValueOrDefault(b))
        .ThenBy(b => b)
        .Take(TopN).ToList();
}

List<int>? RecModel(int reader)
{
    var seen = known[reader].Select(x => (int)x.BookId).ToHashSet();
    var scored = allBooks.Where(b => !seen.Contains(b))
        .Select(b => (Book: b, Score: engine.Predict(new BookRating { UserId = reader, BookId = b }).Score))
        .Where(x => !float.IsNaN(x.Score))
        .OrderByDescending(x => x.Score)
        .Take(TopN).Select(x => x.Book).ToList();
    return scored.Count == 0 ? null : scored;
}


double Precision(List<int> recs, int reader)
{
    var liked = hidden[reader].Where(x => x.Rating >= LikedMin).Select(x => (int)x.BookId).ToHashSet();
    return recs.Count(liked.Contains) / (double)TopN;
}

public class BookRating
{
    [LoadColumn(0)] public float UserId { get; set; }
    [LoadColumn(1)] public float BookId { get; set; }
    [LoadColumn(2), ColumnName("Label")] public float Rating { get; set; }
}

public class BookRatingPrediction
{
    public float Score { get; set; }
}