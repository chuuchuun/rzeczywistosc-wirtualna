# Glinianka VR — moduł Core (Etap III)

Implementacja od zera modułu **Core** (Alla Krylova) oraz projektu Unity dla aplikacji
„Glinianka VR — garncarskie lepienie wazonów w wirtualnej rzeczywistości” (zespół ClayCraft:
Alla Krylova 196722, Kiryl Pashkevich 196687, Pavel Khmialeuski 197055, przedmiot: Rzeczywistość Wirtualna).

Zakres odpowiada zadaniom Alli z harmonogramu Etapu III (`dok3 (2).pdf`, rozdz. 6.2) — wszystkie
sześć zadań zrealizowane w pełnym zakresie dokumentu:

| # | Zadanie z harmonogramu | Gdzie w projekcie |
|---|---|---|
| 1 | Projekt Unity, Meta XR SDK, repozytorium, CI | `Packages/manifest.json`, `ProjectSettings/ProjectVersion.txt`, `.gitignore`, `.github/workflows/ci.yml`, `Assets/Scenes/*.unity`, `Assets/Scripts/Editor/ProjectSetup.cs` |
| 2 | Automat stanów S1–S15 i tabela przejść | `Assets/Scripts/Core/` (`AppStateMachine`, `AppState`, `OverlayState`, `TransitionTable`, `States/S1…S15`), `Assets/Resources/Data/transitions.json` (P01–P28) |
| 3 | Trzy sceny: pracownia, piecownia, malowanie | `Assets/Scenes/{Pracownia,Piecownia,StanowiskoMalarskie}.unity`, `SceneFlow` (`Core/Location.cs`), `LocationStage` (`Unity/LocationStage.cs`) |
| 4 | HUD, menu, pauza, napisy | `Core/HudController.cs`, `Core/States/*`, `Unity/HudView.cs`, `Assets/Resources/Data/localization_pl.json` |
| 5 | Zapis i checkpointy | `Core/SaveGameService.cs`, `Core/SessionManager.cs` |
| 6 | Optymalizacja (60 FPS, LOD) i integracja | `Core/CoreServices.cs`, interfejsy `Shared/Contracts`, `Unity/GameBootstrap.cs` (target 60 FPS, lekkie sceny), testy integracyjne `Assets/Tests/EditMode/` |

Dokumentacja źródłowa (Etap I–III) pozostaje bez zmian — ten projekt jej nie modyfikuje.

---

## 1. Architektura

Zgodnie z Etapem III (rozdz. 2): **Core** zna pozostałe moduły tylko przez interfejsy z
`Glinianka.Shared.Contracts`; moduły Input, Link i Craft nie znają Core i informują je zdarzeniami
(`ClayCentered`, `FiringFinished`, `ConnectionLost`, `ConnectionRestored`, `DevicesConnected`, …).

```
Assets/
  Scenes/            Pracownia.unity, Piecownia.unity, StanowiskoMalarskie.unity (w Build Settings)
  Resources/Data/    transitions.json (P01–P28), patterns.json (4 zadania), palette.json (12 kolorów, 4 narzędzia),
                     localization_pl.json (teksty PL)
  Scripts/
    Shared/          modele wspólne: StateId, GameAction, ToolConfig, ProtocolMessage, SessionData,
                     ScoreResult, TaskPattern (+TaskCatalog), Palette, TelemetryData, Contracts/
    Core/            AppStateMachine, AppState, OverlayState, TransitionTable, Transition,
                     SessionManager, SaveGameService, SceneFlow, HudController, CoreServices, CoreSettings,
                     States/ (S1BootState … S15QuitState, FormingStateBase, CoreStates)
    Input/           ActionMap, HoldDetector, InputRouter, InputFrame, ControllerPose (czysty C#)
    Link/            PairingService, ConnectionMonitor, TutorialController, LocalizationService,
                     PhoneServer, CompanionApp, LinkStub, XrStub   (zastępstwa modułu Kiryla)
    Craft/           CraftStub (zastępstwo modułu Pavla za interfejsem ICraftModule)
    Unity/           GameBootstrap, HudView (IMGUI), KeyboardInputProvider, LocationStage, UnitySceneLoader
    Editor/          ProjectSetup (sceny w Build Settings, Active Input Handling = Both, PlayerSettings)
  Tests/EditMode/    testy NUnit (te same pliki działają w Unity Test Runner i w `dotnet test`)
Tools/
  DotnetTests/       uruchamia testy logiki bez Unity (net10.0, NUnit + Newtonsoft.Json)
  UnityCompileCheck/ kompiluje skrypty warstwy Unity przeciwko DLL z zainstalowanego edytora (bez licencji)
```

### Automat stanów

* `StateId` S1–S15 (+ `End` dla P09), `GameEvent` — zdarzenia z tabeli 1.
* `TransitionTable.LoadFromJson` wczytuje P01–P28 z `transitions.json`; `Resolve(from, event)` zwraca
  stan docelowy (cele dynamiczne `previous`, `checkpoint`, `previousCheckpoint`, `self`, `end`
  rozwiązywane są przez `TransitionContext`).
* `AppStateMachine.Fire(event)` wykonuje przejście: `Exit` → `Hud.Clear` → checkpoint przy wejściu do
  S6–S11 → `Enter`; `PushOverlay`/`PopOverlay` obsługują nakładki S13/S14 (timer i animacje stają).
* `Update(dt)`: timer sesji, `Tick` aktywnego stanu, odliczanie 3–2–1 po P23 (P23 „Wznów”).
* Zdarzenia Link (`ConnectionLost`, `ConnectionRestored`, `ControllersLostTimeout`) są tłumaczone
  w `AppStateMachine` na P25/P26/P27; zdarzenia S2 (`DevicesConnected`, `PairingFailed`) obsługuje `S2PairingState`.
* Checkpointy: automatycznie przy wejściu do każdego stanu rozgrywki S6–S11 (Etap II, 2.2);
  `PreviousCheckpointState` pamiętany dla P14 (S8→S7, S7→S6, S6→S6).

Mapowanie zdarzeń/akcji na przejścia (skrót):

| ID | Przejście | Wyzwalacz |
|---|---|---|
| P01 | S1→S2 | `IXrModule.Initialized` lub A (pomiń logo) |
| P02 | S2→S2 | `ILinkModule.PairingFailed` (błąd / 20 s bez urządzenia) |
| P03 | S2→S3 | `ILinkModule.DevicesConnected` lub B (kontynuuj bez telefonu, tylko z zapisaną konfiguracją) |
| P04/P05 | S3↔S4 | „Samouczek”; ostatni krok (A) lub przytrzymanie B 2 s |
| P06/P07/P08 | S3→S5 / S6–S11 / S15 | Nowa sesja / Kontynuuj (gdy jest zapis) / Zakończ |
| P09/P28 | S15→koniec / S3·S12 | A: Tak / B: Nie |
| P10–P13 | S5→S6→S7→S8→S9 | Start; `ClayCentered`+A; `ShapeAcceptable`+A; `DecorationsSatisfied`+A |
| P14 | S6–S8→checkpoint | przytrzymanie B + A (potwierdzenie) |
| P15/P18 | S5–S11→S13 | Menu (pauza) |
| P16/P17 | S9→S10→S11 | koniec animacji (lub A); `FiringFinished` |
| P19 | S11→S12 | `PaintingSatisfied`+A; ocena i zapis wyniku+miniatury w galerii |
| P20/P21/P22 | S12→S5 / S3 / S15 | Nowa sesja (reset, następne zadanie z 4) / Menu główne / Zakończ |
| P23/P24 | S13→poprzedni / S3 | Wznów (3–2–1) / Zapisz i wyjdź |
| P25–P27 | S6–S11→S14, S14→poprzedni / S13 | utrata łącza; powrót lub A (offline); brak kontrolerów > 30 s |

---

## 2. Uruchomienie i testy

### Testy logiki (nie wymagają Unity)

```powershell
dotnet test Tools/DotnetTests/Glinianka.Core.Tests.csproj
```
130 testów NUnit: tabela przejść P01–P28, pełna ścieżka S1→S12, P07 (kontynuacja z checkpointu),
P14, P15/P18/P23/P24 (pauza, 3–2–1, zapis i wyjście), P25/P26/P27 (utrata łącza), P20/P21/P22/P28/P09,
samouczek, walidacja warunków P11–P13/P19, `SessionManager`, `SaveGameService` (zapis na dysku,
galeria, uszkodzony plik), `HudController` (maks. 2 linie podpowiedzi, napisy z czasem życia, migawka
HUD przywracana po nakładce S13/S14), `InputRouter`/`ActionMap`/`HoldDetector`, `PairingService`
(kod 4-cyfrowy, 5 min), `ConnectionMonitor` (5 s / 2 s / 30 s / 10 prób co 3 s), `LinkStub`
(parowanie startuje dopiero po `StartPairing`), `CraftStub` (centrowanie < 5 mm przez 2 s, wypał 60 s,
pauza), modele Shared i lokalizacja.

### Kontrola kompilacji skryptów Unity (bez licencji)

```powershell
dotnet build Tools/UnityCompileCheck/Glinianka.UnityCompileCheck.csproj
```
Kompiluje `Shared`, `Core`, `Input`, `Link`, `Craft`, `Unity` i `Editor` przeciwko
`UnityEngine.*.dll` / `UnityEditor.CoreModule.dll` z Unity 6000.6.7f1.

### Smoke test w zbudowanym playerze (~30 s)

```powershell
$p = Start-Process -FilePath ".\Build\Windows\GliniankaVR.exe" -ArgumentList "-batchmode","-gliniankaSmoke","-logFile","$env:TEMP\glinianka_smoke.log" -Wait -PassThru
"ExitCode: $($p.ExitCode)"
Select-String -Path "$env:TEMP\glinianka_smoke.log" -Pattern "\[Glinianka\]\[SMOKE\]" | ForEach-Object { $_.Line }
```
Sterownik `SmokeTestDriver` (`-gliniankaSmoke`) przechodzi w prawdziwym runtime całą ścieżkę
S1→S2→S3→S5→S6→S7 (pauza S13 i odliczanie 3–2–1)→S8 (P25/P26: utrata i powrót telefonu)→S9→S10
(Piecownia)→S11 (StanowiskoMalarskie)→S12 (wynik i galeria na dysku)→P20 (zadanie 2/4, Pracownia)→
S3→S15→P09. Oczekiwane: `ExitCode: 0`, linia `[Glinianka][SMOKE] PASS`, 36 wpisów `ok:`.
Smoke zapisuje do katalogu tymczasowego (nie rusza `savegame.json` gracza). Player można też
zbudować samemu: `Unity.exe -batchmode -nographics -quit -projectPath . -buildWindows64Player Build\Windows\GliniankaVR.exe`.

### Unity Editor (6000.6.7f1)

Wymagane zalogowanie w Unity Hub (darmowa licencja Personal). Projekt zweryfikowany na Unity
6000.6.7f1: pakiety pobrane, wszystkie asemblacje `Glinianka.*` skompilowane, EditMode 126/126
(przed ostatnimi poprawkami; po nich 130/130 w `dotnet test`), build Windows i smoke PASS.

1. Unity Hub → Add → `GliniankaVR` (wersja 6000.6.7f1). Pierwsze otwarcie pobierze pakiety
   (Meta XR SDK Core 210.0.0, XR Interaction Toolkit 3.7.0, OpenXR 1.19.0, XR Management 4.7.0,
   Input System 1.20.2, Newtonsoft Json 3.2.2, Test Framework 1.8.0, uGUI 2.6.0). Potrzebny internet.
2. Po zaimportowaniu skrypt `ProjectSetup` (`[InitializeOnLoad]`) automatycznie ustawi sceny w
   Build Settings i `Active Input Handling = Both`; można też wywołać ręcznie menu
   **Glinianka → Setup Project (scenes + build settings)** (albo batchmode:
   `Unity.exe -batchmode -quit -projectPath . -executeMethod Glinianka.EditorTools.ProjectSetup.Setup`).
3. Otwórz dowolną z trzech scen (`Assets/Scenes/Pracownia.unity`) i wciśnij **Play**.
   `GameBootstrap` tworzy się sam (`RuntimeInitializeOnLoadMethod`) i składa cały moduł Core.

Testy EditMode: okno **Window → General → Test Runner → EditMode → Run All** albo
`Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml`.

Test PlayMode (`Assets/Tests/PlayMode/BootstrapPlayModeTests.cs`) uruchamia się z okna Test Runner.
Uwaga: w batchmode na tej maszynie edytor wisi po wejściu w Play mode na skryptach editorowych
Meta XR SDK (`OVRConfig` pokazuje dialog w batchmode, `BlocksContentManager`) — to nie jest błąd
aplikacji; dlatego runtime weryfikujemy smoke testem w zbudowanym playerze (bez skryptów edytora).

### Sterowanie w podglądzie (klawiatura zamiast Meta Quest Touch)

| Klawisz | Odpowiednik |
|---|---|
| Enter | A (zatwierdź / dalej / przytrzymaj 2 s = start wypału w S10) |
| Backspace | B (wstecz; przytrzymaj 2 s w formowaniu = powrót do checkpointu, potem A) |
| X / Y | X (cofnij) / Y (pomoc, prowadnice; przytrzymaj 2 s = recentruj) |
| Tab | Menu (pauza) |
| Strzałki lub WASD | LS (nawigacja po menu, w formowaniu obrót koła) |
| Shift | RT (docisk: centrowanie, kształtowanie, cięcie, malowanie) |
| Ctrl / G | LT (magnes) / RG (uchwyt) |
| F9 | symulacja utraty / powrotu telefonu (S14, P25/P26) |

Typowy przebieg: `XrStub` po 0,8 s przechodzi P01 → S2; `LinkStub` po ~4 s symuluje połączenie
telefonu (P03) → S3. Dalej: Enter (Nowa sesja) → Enter (Start) → przytrzymaj Shift ~3 s (centrowanie)
→ Enter → przytrzymaj Shift ~4 s (profil) → Enter → przytrzymaj Shift ~2,5 s (zdobienia) → Enter →
animacja przeniesienia (Piecownia) → przytrzymaj Enter 2 s (start wypału, 60 s) → malowanie:
przytrzymaj Shift ~1,5 s → Enter → wyniki; dalej „Nowa sesja” (kolejne zadanie 2/4), „Menu główne”
albo „Zakończ”.

---

## 3. Decyzje i uproszczenia (świadome odstępstwa / braki)

* **Zastępstwa modułów innych osób.** `LinkStub`, `XrStub`, `CraftStub` oraz `InputRouter` z
  `KeyboardInputProvider` to działające namiastki modułów Kiryla (Input/Link) i Pavla (Craft),
  potrzebne do integracji i testów Core. Implementują interfejsy z `Shared/Contracts` — prawdziwe
  moduły podmienia się bez zmian w Core. Samouczek (6 kroków), parowanie (kod 4-cyfrowy, 5 min),
  monitor połączenia (5 s / 2 s / 30 s, 10 prób co 3 s) i lokalizacja PL są funkcjonalne.
* **Sceny** zawierają tylko ustawienia (jak w szablonie Unity 6000.6.7f1); kamerę, światło, podłogę
  i bryły stanowisk (koło z gliną, piec z wazonem, stół malarski) buduje w kodzie `LocationStage`
  przy każdej zmianie lokacji z `SceneFlow`. Docelowe modele FBX/glTF, animacje (12 klipów) i rig
  Meta XR (kamera XR) nie są częścią zadania Core.
* **Optymalizacja** ogranicza się do `Application.targetFrameRate = 60`, vsync, czystego C# w logice
  (zero alokacji w `Tick` tam, gdzie to możliwe) i lekkich scen; LOD siatki gliny (3 poziomy, limit
  4 tys. wierzchołków) należy do modułu Craft.
* **Tabela przejść** zawiera dokładnie P01–P28 oraz dwie reguły UI spoza numeracji tabeli 1:
  `UI-01` (S5→S3, „B: Wróć” w briefingu — brak w tabeli 1) i rozszerzenie P15 o S4 (tabela 3:
  „S4: Menu pauza”). Dodatkowo „Menu: zapisz i wyjdź” w S14 (tabela 3) obsługuje
  `AppStateMachine.SaveAndExitToMenu()` (ten sam skutek co P24).
* **P09** (S15→koniec) nie zmienia stanu: podnosi `ExitRequested`; w Unity `GameBootstrap` kończy grę
  (`Application.Quit`, w edytorze zatrzymuje Play), a `S15QuitState` wcześniej zapisuje preferencje.
* **P20** („Nowa sesja” z wyników): `AdvanceTask()` (1→2→3→4→1) + reset czasu i snapshotów z
  zachowaniem konfiguracji; timer startuje ponownie dopiero w P10.
* **Tryb swobodny** P19 („≥ 20 s”): warunek `PaintingSatisfied` dostarcza moduł Craft; `CraftStub`
  używa progu pokrycia 50%.
* `HudController` jest czystym C# (bez `UnityEngine`), widok rysuje `HudView` w IMGUI.
* `ProjectSettings/*.asset`, `Packages/packages-lock.json`, pliki `.meta` oraz wygenerowane ustawienia
  Meta XR/OpenXR (`Assets/Oculus`, `Assets/XR`, `Assets/XRI`, `Assets/Resources/*Settings*.asset`)
  są w repozytorium. `Assets/Resources/DevAgentSettings.asset` (lokalny token Meta Immersive
  Debugger) jest w `.gitignore` i nie jest commitowany.
* **Sceny w Unity 6.6:** `SceneManager.LoadScene(name, Single)` kończy przełączanie sceny po
  powrocie z wywołania, dlatego `GameBootstrap` startuje automat w `Start()`, `UnitySceneLoader`
  nie przeładowuje już aktywnej sceny, a `LocationStage.Build(location, scene)` buduje środowisko
  w konkretnej załadowanej scenie (wywoływane z `SceneManager.sceneLoaded`).

## 4. Stan repozytorium

* Repozytorium GitHub: `rzecywistosc-wirtualna`, gałąź robocza `feature/core`.
* Weryfikacja w tym środowisku: `dotnet test` → **130/130 passed**;
  `dotnet build Tools/UnityCompileCheck` → **0 errors, 0 warnings**;
  Unity EditMode (przed ostatnimi 4 testami) → **126/126 passed**;
  smoke w zbudowanym playerze (`Build/Windows/GliniankaVR.exe -batchmode -gliniankaSmoke`) → **PASS**.

---

## 5. Moduł Craft (Pavel Khmialeuski) — gałąź `feature/craft`

Zakres z harmonogramu Etapu III do 28.12: **siatka gliny i centrowanie**, **narzędzia, magnes, cofanie**,
**fizyka gliny i zawalenie ścianki**. `CraftModule` zastępuje `CraftStub` za tym samym interfejsem
`ICraftModule`; fazy jeszcze niezaimplementowane (S8 zdobienia, S10 wypał, S11 malowanie, S12 ocena)
działają nadal na logice `CraftStub`, więc pełna ścieżka S1→S12 działa przez cały czas.

### Pliki

| Warstwa | Pliki | Co robią |
|---|---|---|
| Logika (czysty C#, `Assets/Scripts/Craft`, testowana w `dotnet test`) | `ClayProfile` | bryła 32×32 (promień zewnętrzny i wewnętrzny), objętość, grubość, „brudne” pierścienie, migawka bajtowa |
| | `WheelController` | obroty z LS, centrowanie dociskiem RT, `CenterStable` (< 5 mm przez 2 s → P11) |
| | `ClayDeformer` | `Press` (z zachowaniem objętości), `Cut`, `AddClay` (RG), `Smooth`; cofanie 20 pociągnięć |
| | `ClayPhysics` | opór zależny od obrotów, zawalenie przy ściance < 3 mm lub zbyt wychylonej (`WallCollapsed`) |
| | `Tools`, `MagnetSnap` | pętla, rylec, gładzik, wałeczek; magnes LT, głębokość z RT |
| | `ShapeAnalysis` | P12: grubość 6–12 mm na ≥ 90% powierzchni, profil ≤ 8% od wzoru (poza trybem swobodnym); symetria |
| | `ClayMeshData` | wierzchołki, normalne, UV, trójkąty 3 poziomów LOD (≈ 2,1 tys. wierzchołków, limit 4 tys.) |
| | `CraftInput`, `ICraftDriver`, `CraftModule` | wejście klatki (poza, RT, LT, RG, gałki) i pętla formowania S6/S7 |
| Widok (`Assets/Scripts/CraftView`, asmdef `Glinianka.CraftView`) | `ClayMeshView`, `CraftPresenter` | `Mesh` gliny na kole w pracowni (zamiast bryły z `LocationStage`), obrót z kołem, główka narzędzia, poza z kontrolera lub myszy |
| Unity (`Assets/Scripts/Unity`) | `CraftInputMapper`, zmiany w `GameBootstrap`, `LocationStage`, `SmokeTestDriver` | `InputFrame` → `CraftInput`; `CraftModule` w grze, `CraftStub` w smoke teście; zdarzenie `LocationStage.Built` |

Układy współrzędnych: `CraftInput.ToolPosition` jest w układzie głowicy koła (środek głowicy, Y w górę, metry);
profil gliny obraca się z kołem, więc `CraftModule` przelicza pozę do układu gliny (`ToClayFrame`).

### Sterowanie w edytorze (bez gogli)

Mysz — położenie narzędzia (płaszczyzna przez oś koła), **LPM** lub **Shift** — docisk (RT), **Ctrl** — magnes (LT),
**G** — doklej glinę (RG), **W/S** — obroty koła, **kółko myszy** — rozmiar narzędzia, **1–4** — pętla / rylec /
gładzik / wałeczek. Poza VR glina jest powiększona 3× (`CraftPresenter.PreviewScale`). W S6: rozkręć koło (W),
potem trzymaj LPM z kursorem na glinie. W S7: otwórz bryłę od góry wzdłuż osi, potem wyciągaj ścianki.

### Weryfikacja

* `dotnet test Tools/DotnetTests/Glinianka.Core.Tests.csproj` → **220/220 passed** (130 testów Core + 90 Craft),
  w tym integracja S6→S7 z prawdziwym automatem stanów i „skryptowy garncarz”, który samymi pozami kontrolera
  spełnia P12. Pokrycie linii logiki Craft (coverlet) ≈ 95%.
* Unity 6000.6.7f1, Test Runner: **EditMode 220/220**, **PlayMode 24/24** (`BootstrapPlayModeTests`,
  `CraftPlayModeTests`, `CraftViewPlayModeTests`: siatka i LOD, glina na kole, poza narzędzia, głowica,
  obrót z kołem, mapowanie wejścia, CONFIG z telefonu → narzędzie). Play w `Pracownia.unity` bez błędów.
  Z linii poleceń (projekt nie może być otwarty w edytorze):
  `Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults pm.xml`.
* Naprawione przy okazji testów PlayMode: `UnitySceneLoader` ładował Pracownię w trybie `Single`, co usuwało scenę
  `InitTestScene…` razem z kontrolerem testów — każdy test PlayMode wisiał na zawsze (także na `dev`). Pod test
  runnerem lokacje ładują się teraz addytywnie. Scena spoza Build Settings jest wykrywana przez
  `Application.CanStreamedLevelBeLoaded` (`LoadScene` nie rzuca wyjątku). Test Bootstrap nie zakłada już braku
  zapisu (po wcześniejszej sesji pierwsza pozycja menu to „Kontynuuj”).

### Otwarte sprawy

* **Checkpointy nie zapisują kształtu gliny.** `ICraftModule` nie ma zapisu/odczytu gliny, więc P14 (S8→S7) i
  P07 („Kontynuuj”) nie przywracają kształtu. Propozycja: `byte[] CaptureClay()` / `RestoreClay(byte[])`
  w kontrakcie, Core zapisuje wynik w `SessionData.claySnapshot` (`ClayProfile.ToBytes/FromBytes` już są).
* Poza kontrolera w goglach: `CraftPresenter.TrackingSpace` trzeba wskazać po dodaniu rigu Meta XR.
* Strojenie w goglach (`CraftSettings`): rozmiar startowej bryły (wazon dochodzi do limitu 34 cm), szybkość
  odkształcania, progi zawalenia.
