using Biblioteca.Data;
using Biblioteca.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.ML;
using Microsoft.ML.Trainers;

namespace Biblioteca.Services;

public class RecommenderTrainer(LibraryContext db, IWebHostEnvironment env)
{
    public async Task<(double Rmse, int Count)> TrainAsync()
    {
        // 1. Citim evaluările din baza de date și le transformăm în BookRating
        var rows = await db.Rating.AsNoTracking()
            .Select(r => new { r.ReaderId, r.BookID, r.Stars })
            .ToListAsync();

        if (rows.Count == 0)
            return (0, 0);   // nu avem din ce învăța

        var ratings = rows.Select(r => new BookRating
        {
            UserId = r.ReaderId,
            BookId = r.BookID,
            Rating = r.Stars
        }).ToList();

        // 2. Încărcăm datele, le împărțim și folosim același pipeline ca la Î4
        var ml = new MLContext(seed: 1);
        IDataView data = ml.Data.LoadFromEnumerable(ratings);
        var split = ml.Data.TrainTestSplit(data, testFraction: 0.2);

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

        ITransformer model = pipeline.Fit(split.TrainSet);

        // 3. Evaluăm pe setul de test și salvăm modelul peste cel vechi
        var m = ml.Regression.Evaluate(model.Transform(split.TestSet));

        var path = Path.Combine(env.ContentRootPath, "MLModels", "BookRecommender.zip");
        ml.Model.Save(model, data.Schema, path);

        return (m.RootMeanSquaredError, ratings.Count);
    }
}
