namespace Matching.Domain;

public sealed class Pair
{
    public Guid A { get; set; }
    public Guid B { get; set; }
    public short VoteA { get; set; }
    public short VoteB { get; set; }
    public string? SavedNameA { get; set; }
    public string? SavedNameB { get; set; }
    public bool BlockA { get; set; }
    public bool BlockB { get; set; }
    public Guid? MatchId { get; set; }
    public DateTime? MatchedAt { get; set; }
    public bool Pending { get; set; }

    public void Vote(Guid actor, bool like)
    {
        short vote = like ? (short)1 : (short)-1;
        if (actor == A) VoteA = vote;
        else VoteB = vote;
        if (VoteA != 1 || VoteB != 1 || MatchId.HasValue) return;
        MatchId = Guid.NewGuid();
        MatchedAt = DateTime.UtcNow;
        Pending = true;
    }

    public void ClearMatch()
    {
        VoteA = VoteB = 0;
        MatchId = null;
        MatchedAt = null;
        Pending = false;
    }

    public void Block(Guid actor, bool value)
    {
        if (actor == A) BlockA = value;
        else BlockB = value;
        if (value) ClearMatch();
    }
}
