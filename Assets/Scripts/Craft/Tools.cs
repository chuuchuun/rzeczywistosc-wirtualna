#nullable enable
using System;
using Glinianka.Shared;

namespace Glinianka.Craft
{
    /// <summary>
    /// Narzedzie (Etap III: ToolBase - config, pose; Tick, Apply). Glowica narzedzia to kula; jej promien
    /// zalezy od rozmiaru z telefonu (ToolConfig.Size) i prawej galki. Narzedzia formujace: petla, rylec,
    /// gladzik, waleczek; malarskie (pedzel, gabka, walek) dochodza w fazie malowania.
    /// </summary>
    public abstract class ToolBase
    {
        /// <summary>Najmniejszy i najwiekszy promien glowicy [m] dla rozmiaru 0..1.</summary>
        public const float MinRadius = 0.004f;
        public const float MaxRadius = 0.025f;

        private float _size = 0.5f;

        public abstract ToolType Type { get; }

        /// <summary>Rozmiar 0..1 (ToolConfig.Size, zmieniany prawa galka).</summary>
        public float Size
        {
            get => _size;
            set => _size = float.IsNaN(value) ? 0.5f : (value < 0f ? 0f : (value > 1f ? 1f : value));
        }

        /// <summary>Mnoznik promienia wzgledem rozmiaru (rylec jest waski).</summary>
        protected virtual float RadiusScale => 1f;

        /// <summary>Mnoznik szybkosci odksztalcania.</summary>
        public virtual float Speed => 1f;

        /// <summary>Promien glowicy [m].</summary>
        public float Radius => (MinRadius + (MaxRadius - MinRadius) * _size) * RadiusScale;

        /// <summary>Dziala na glinie w kontakcie; amount = ulamek drogi do celu w tej klatce (ClayPhysics.DeformAmount).</summary>
        public abstract bool Apply(ClayDeformer deformer, ToolContact contact, float amount);

        /// <summary>Narzedzie dla typu z telefonu; narzedzia malarskie w fazie formowania - null.</summary>
        public static ToolBase? Create(ToolType type)
        {
            switch (type)
            {
                case ToolType.Petla: return new LoopTool();
                case ToolType.Rylec: return new StylusTool();
                case ToolType.Gladzik: return new SmootherTool();
                case ToolType.Waleczek: return new RollerTool();
                default: return null;
            }
        }
    }

    /// <summary>Petla: zbiera (wycina) glina - narzedzie subtraktywne.</summary>
    public sealed class LoopTool : ToolBase
    {
        public override ToolType Type => ToolType.Petla;
        public override bool Apply(ClayDeformer deformer, ToolContact contact, float amount) => deformer.Cut(contact, amount);
    }

    /// <summary>Rylec: waskie naciecia i rowki - subtraktywny, glowica 0.35 rozmiaru.</summary>
    public sealed class StylusTool : ToolBase
    {
        public override ToolType Type => ToolType.Rylec;
        protected override float RadiusScale => 0.35f;
        public override bool Apply(ClayDeformer deformer, ToolContact contact, float amount) => deformer.Cut(contact, amount);
    }

    /// <summary>Gladzik: wygladza nierownosci, nie zmienia objetosci.</summary>
    public sealed class SmootherTool : ToolBase
    {
        public override ToolType Type => ToolType.Gladzik;
        public override float Speed => 0.6f;
        public override bool Apply(ClayDeformer deformer, ToolContact contact, float amount) => deformer.Smooth(contact, amount);
    }

    /// <summary>Waleczek: dociska scianke; wycisnieta glina podnosi bryle (zachowanie objetosci).</summary>
    public sealed class RollerTool : ToolBase
    {
        public override ToolType Type => ToolType.Waleczek;
        public override bool Apply(ClayDeformer deformer, ToolContact contact, float amount) => deformer.Press(contact, amount);
    }
}
