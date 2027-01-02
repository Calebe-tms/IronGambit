using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>A névoa de <see cref="Explore.Fog"/> em imagem: preta no que nunca foi visto, meio escura no que ficou para trás. A mesma serve ao chão e aos mapas.</summary>
public sealed class FogTexture(Explore walk)
{
    private int _seen = -1;

    public ImageTexture Texture { get; } = ImageTexture.CreateFromImage(Image.CreateEmpty(Explore.FogSize, Explore.FogSize, false, Image.Format.Rgba8));

    /// <summary>Refaz a imagem só quando a névoa mudou.</summary>
    public void Refresh()
    {
        if (_seen == walk.FogRevision) return;
        _seen = walk.FogRevision;
        var bytes = new byte[walk.Fog.Count * 4];
        for (int i = 0; i < walk.Fog.Count; i++) bytes[i * 4 + 3] = walk.Fog[i] switch { Explore.Unseen => 255, Explore.Explored => 120, _ => 0 };
        Texture.Update(Image.CreateFromData(Explore.FogSize, Explore.FogSize, false, Image.Format.Rgba8, bytes));
    }
}
