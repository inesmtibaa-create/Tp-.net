namespace aspcoreFirstApp.Services;

// Résultat d'une opération métier : succès, ou message d'erreur à afficher à l'utilisateur
public record OperationResult(bool Success, string? Error = null)
{
    public static OperationResult Ok() => new(true);
    public static OperationResult Fail(string error) => new(false, error);
}
