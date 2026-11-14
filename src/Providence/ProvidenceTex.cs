using UnityEngine;
using Verse;

[StaticConstructorOnStartup]
public static class ProvidenceTex
{
    public static readonly Texture2D MaleUsually = ContentFinder<Texture2D>.Get("UI/Icons/Gender/MaleUsually");
    public static readonly Texture2D Randomize = ContentFinder<Texture2D>.Get("UI/Buttons/Randomize");
    public static readonly Texture2D FemaleUsually = ContentFinder<Texture2D>.Get("UI/Icons/Gender/FemaleUsually");
}