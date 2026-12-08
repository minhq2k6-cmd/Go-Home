public sealed class SecretRevealState
{
    public SecretType Type { get; }
    public bool IsRevealed { get; private set; }
    public bool IsOriginallyNormal => Type == SecretType.Normal;
    public int RequiredOtherPlacements => (int)Type;

    public SecretRevealState(SecretType type)
    {
        if (type != SecretType.Normal && type != SecretType.Secret1 && type != SecretType.Secret2)
            throw new System.ArgumentOutOfRangeException(nameof(type));
        Type = type;
        IsRevealed = type == SecretType.Normal;
    }

    public void ObserveOtherPlacements(int successfulOtherPlacementsInThisHand)
    {
        if (successfulOtherPlacementsInThisHand >= RequiredOtherPlacements) Reveal();
    }

    public void Reveal() { IsRevealed = true; }
}