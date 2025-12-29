using System;

public class ActionRecord
{
    // Unique ID for the action record
    public string Id { get; set; } = Guid.NewGuid().ToString();

    // Foreign key to the Email/Interaction
    public string InteractionId { get; set; } = "";

    // Comment for this action
    public string Comment { get; set; } = "";

    // Disposition of the ticket
    public string Disposition { get; set; } = "";

    // Sub Disposition
    public string SubDisposition { get; set; } = "";

    // Timestamp when this action was created
    public DateTime CreatedDateTimeUtc { get; set; } = DateTime.UtcNow;
}
