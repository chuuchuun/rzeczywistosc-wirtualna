#nullable enable
using Glinianka.Shared.Contracts;

namespace Glinianka.Craft
{
    /// <summary>
    /// Modul Craft widziany przez warstwe Unity: kontrakt dla Core (<see cref="ICraftModule"/>) plus petla klatki.
    /// Implementuja go CraftModule (gra) i CraftStub (smoke test i testy Core).
    /// </summary>
    public interface ICraftDriver : ICraftModule
    {
        /// <summary>Wejscie z kontrolerow w tej klatce.</summary>
        void SetInput(CraftInput input);

        /// <summary>Krok symulacji; frozen = pauza/nakladka S13/S14.</summary>
        void Tick(float dt, bool frozen);
    }
}
