using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace aspcoreFirstApp.Models;

// Document MongoDB (avis client). Pas de migration, pas de schéma imposé :
// les champs optionnels peuvent être absents d'un document à l'autre.
[BsonIgnoreExtraElements]
public class Review
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public int MovieId { get; set; }   // référence "logique" vers SQL (aucune contrainte)
    public string Author { get; set; } = string.Empty;

    [BsonIgnoreIfNull] public int? Rating { get; set; }          // note sur 5
    [BsonIgnoreIfNull] public string? Comment { get; set; }
    [BsonIgnoreIfNull] public List<string>? Tags { get; set; }   // étiquettes
    [BsonIgnoreIfNull] public bool? Spoiler { get; set; }
    [BsonIgnoreIfNull] public string? Language { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
