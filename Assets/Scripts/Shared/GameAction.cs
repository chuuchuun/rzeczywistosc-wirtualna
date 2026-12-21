#nullable enable
namespace Glinianka.Shared
{
    /// <summary>
    /// Akcje wyjsciowe modulu Input (InputRouter.OnAction). Mapowanie przyciskow
    /// na akcje zalezne od stanu opisuja tabele 2 i 3 z Etapu II.
    /// </summary>
    public enum GameAction
    {
        None = 0,

        /// <summary>A (tap) - zatwierdzenie / wybor.</summary>
        Confirm = 1,

        /// <summary>B (tap) - wstecz / anulowanie.</summary>
        Back = 2,

        /// <summary>X - cofniecie ostatniej deformacji lub pociagniecia.</summary>
        Undo = 3,

        /// <summary>Y (tap) - pomoc / prowadnice / szablony.</summary>
        Help = 4,

        /// <summary>Menu - pauza lub zamkniecie panelu.</summary>
        Menu = 5,

        /// <summary>LS w gore - nawigacja po listach.</summary>
        NavigateUp = 6,

        /// <summary>LS w dol - nawigacja po listach.</summary>
        NavigateDown = 7,

        /// <summary>A przytrzymane 2 s - start wypalu w S10.</summary>
        HoldConfirm = 8,

        /// <summary>B przytrzymane - powrot do checkpointu (S6-S8) / pominiecie samouczka (S4).</summary>
        HoldBack = 9,

        /// <summary>Y przytrzymane 2 s - recentrowanie widoku.</summary>
        HoldHelp = 10
    }
}
