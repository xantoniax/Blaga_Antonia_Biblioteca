namespace Biblioteca.Models;

public record RecommendationDto(int BookId, string Title, float Score, bool Fallback);


public record RecommendationResponse(int ReaderId, int Ratings, int Threshold,
                                     string Method, List<RecommendationDto> Recommendations);