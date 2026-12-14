# Colvert — Étape 1 « Il vit » : plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Un `.exe` Windows où Colvert marche, tombe, se pose sur les fenêtres et le sol, réagit à la souris, a ses 4 jauges et son humeur, se nourrit, joue à la balle, se cache en plein écran ou en Ne pas déranger, et se sauvegarde.

**Architecture:** `Colvert.Core` (net8.0, aucune API Windows) contient toute la logique testable : géométrie, plateformes, physique, jauges, humeur, cerveau, animation procédurale, souris, sauvegarde. `Colvert.App` (net8.0-windows, WPF + WinForms pour l'icône de zone de notification) capte le monde via Win32, fait tourner la boucle et dessine. `Colvert.Tests` (xUnit, net8.0-windows) teste Core et les fonctions pures d'App.

**Tech Stack:** C# 12, .NET 8, WPF, WinForms (NotifyIcon seulement), P/Invoke Win32/DWM, System.Text.Json, xUnit, GitHub Actions `windows-latest`. Outil Python 3 + Pillow + numpy pour les sprites.

**Spec:** `docs/superpowers/specs/2026-12-14-colvert-design.md` (+ `docs/dialogues-colvert.md`, utilisé à l'étape 2).

## Global Constraints

- Aucun SDK .NET dans l'environnement de Claude : **compiler et tester = pousser sur GitHub et lire le résultat du workflow**. Tant que le dépôt de Flo n'est pas connecté, on commite localement et la première poussée vérifie tout.
- Aucune ressource Nintendo : ni nom, ni phrase, ni son, ni image. Seuls les sprites de Flo.
- Unités du monde = **pixels physiques**. Manifeste `PerMonitorV2`. Les constantes « px » ci-dessous sont à l'échelle 100 % et se multiplient par le facteur d'échelle de l'écran courant.
- Fenêtre de Colvert : sans bordure, transparente, `Topmost`, hors barre des tâches, `WS_EX_TOOLWINDOW` + **`WS_EX_NOACTIVATE`** (ne prend jamais le focus).
- Performance : < 2 % CPU au repos, < 100 Mo de mémoire. Boucle 30 i/s, capteur de fenêtres 10 Hz, jauges mises à jour chaque seconde.
- Jauges 0–100, 100 = bien, plancher **10**. Hors ligne : 25 % du temps écoulé, plafonné à 48 h.
- Sauvegarde : `%APPDATA%\Colvert\save.json`, écriture atomique + `save.json.bak`, toutes les 60 s et à la fermeture.
- Ne pas déranger : **Ctrl+Alt+C**.
- Sprite affiché ≈ 110 px de haut à 100 %.
- Fenêtres d'interface (plus tard) : claires, aérées, crème/blanc, coins arrondis.
- Livrable : `Colvert.exe` unique et autonome (`win-x64`), plus `LISEZMOI.md`.

## Review Focus

1. **La fenêtre sous Colvert est fermée, réduite ou déplacée** : il suit le déplacement, ou tombe si elle disparaît. Testé dans la tâche 4 (`Rides_platform_that_moves`, `Falls_when_platform_disappears`).
2. **Plusieurs écrans avec des coordonnées négatives** (écran secondaire à gauche ou au-dessus du principal) : les plateformes et le sol restent corrects. Testé dans la tâche 3 (`Floor_on_monitor_with_negative_coordinates`).
3. **Colvert lancé hors de tout écran**, ou dans un trou entre deux écrans : il est ramené dans l'écran le plus proche, il ne disparaît jamais. Testé dans la tâche 4 (`Body_outside_all_monitors_is_rescued`).
4. **Fichier de sauvegarde corrompu, vide, ou horloge qui recule** : il repart de la `.bak` puis d'un état neuf, et un temps écoulé négatif ne fait rien. Testé dans la tâche 8 (`Corrupt_save_falls_back_to_bak`, `Negative_offline_elapsed_is_noop`).
5. **Jeu ou vidéo en plein écran pendant que Colvert est tenu ou en train de tomber** : il se cache quand même, et réapparaît posé au sol. Testé dans la tâche 9 (`Hides_on_fullscreen_regardless_of_state`).

---

## Structure des fichiers

```
Colvert.sln
Directory.Build.props                 # net SDK settings communs (Nullable, ImplicitUsings, LangVersion)
.github/workflows/build.yml
LISEZMOI.md
tools/extract_sprites.py
src/Colvert.Core/
  Geometry/RectI.cs                   # record struct RectI(int Left,int Top,int Right,int Bottom)
  World/WorldSnapshot.cs              # WindowInfo, MonitorInfo, WorldSnapshot
  World/PlatformBuilder.cs            # plateformes visibles + sols
  Physics/PhysicsEngine.cs            # Body, gravité, atterrissage, transport, sauvetage
  Needs/Needs.cs, NeedsEngine.cs      # jauges, usure, soins, hors ligne
  Mood/MoodResolver.cs
  Behavior/BehaviorBrain.cs, PoseResolver.cs
  Animation/ProceduralAnimator.cs
  Interaction/CursorTracker.cs
  Save/SaveData.cs, SaveStore.cs
src/Colvert.App/
  app.manifest, App.xaml(.cs)
  Win32/Native.cs                     # P/Invoke
  Win32/WindowSensor.cs               # -> WorldSnapshot
  Win32/SystemState.cs                # plein écran, inactivité, curseur
  VisibilityPolicy.cs
  Skins/SkinLoader.cs + skins/defaut/*.png + skin.json (Resource)
  PetWindow.xaml(.cs)
  Props/PropWindow.cs, Food.cs, Ball.cs
  Shell/TrayMenu.cs, Hotkey.cs
  GameLoop.cs
tests/Colvert.Tests/                  # un fichier de tests par classe testée
```

---

### Task 1 : Squelette, CI et `.exe` vide

**Files:**
- Create: `Colvert.sln`, `Directory.Build.props`, `src/Colvert.Core/Colvert.Core.csproj`, `src/Colvert.App/Colvert.App.csproj`, `src/Colvert.App/app.manifest`, `src/Colvert.App/App.xaml(.cs)`, `tests/Colvert.Tests/Colvert.Tests.csproj`, `tests/Colvert.Tests/SmokeTests.cs`, `.github/workflows/build.yml`, `.gitignore`

**Interfaces:**
- Produces : les trois projets ; `Colvert.Tests` référence Core et App ; l'artefact `Colvert` publié par la CI.

- [ ] **Step 1 :** csproj.
  - Core : `net8.0`.
  - App : `net8.0-windows`, `OutputType=WinExe`, `UseWPF`, `UseWindowsForms`, `ApplicationManifest=app.manifest`, `AssemblyName=Colvert`.
  - Tests : `net8.0-windows`, xUnit, `Microsoft.NET.Test.Sdk`.
  - `Directory.Build.props` : `Nullable=enable`, `ImplicitUsings=enable`, `LangVersion=latest`.
- [ ] **Step 2 :** `app.manifest`. Déclare `<dpiAwareness>PerMonitorV2</dpiAwareness>` et `<dpiAware>true/pm</dpiAware>`.
- [ ] **Step 3 :** `App.xaml`. `ShutdownMode=OnExplicitShutdown`, aucune fenêtre au démarrage pour l'instant.
- [ ] **Step 4 :** test `SmokeTests.Core_assembly_loads`. Il vérifie que `typeof(Colvert.Core.Geometry.RectI).Assembly` n'est pas null ; créer `RectI` ici.
- [ ] **Step 5 :** `build.yml`, déclenché sur push et PR, runner `windows-latest`. Étapes :
  1. `actions/setup-dotnet@v4` (8.0.x) ;
  2. `dotnet test -c Release` ;
  3. `dotnet publish src/Colvert.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish` ;
  4. `actions/upload-artifact@v4` (nom `Colvert`, `publish/Colvert.exe` + `LISEZMOI.md`) ;
  5. sur tag `v*` : `softprops/action-gh-release@v2` avec le même fichier.
- [ ] **Step 6 : vérifier.** Pousser. Expected : workflow vert, 1 test passé, artefact `Colvert` présent.
- [ ] **Step 7 :** commit « scaffold solution and CI ».

### Task 2 : Extraction des sprites

**Files:**
- Create: `tools/extract_sprites.py`, `src/Colvert.App/skins/defaut/{front,profile,back,three_quarter,joy,angry,love,sad,surprised,laugh,walk,wave,sleep,think}.png`, `src/Colvert.App/skins/defaut/skin.json`, `src/Colvert.App/colvert.ico`

**Interfaces:**
- Produces : le format de `skin.json`, lu par `SkinLoader` (tâche 10) :
  ```json
  { "name": "defaut", "profileFaces": "left",
    "poses": { "Front": { "frames": ["front.png"], "footY": 0.97 }, "...": {} } }
  ```
  - `footY` : position des pieds, en fraction de la hauteur de l'image.
  - Les clés de `poses` sont les noms de l'enum `Pose` (tâche 6).

- [ ] **Step 1 :** `extract_sprites.py <image> <outdir>`.
  - Les boîtes des 14 cases sont codées en dur, mesurées sur l'image 1344×615. Elles excluent les légendes et les titres de section.
  - Fond : on calcule la couleur du papier (médiane des bords). On remplit depuis les bords de la case tous les pixels connectés proches du papier : distance RGB < 38, ou pixel gris clair peu saturé (lignes du quadrillage, saturation < 0,12 et luminosité > 0,72).
  - On garde toutes les composantes non-fond de plus de 40 px, pour conserver les emotes détachées.
  - Contour : érosion de 1 px puis flou alpha de 1 px.
  - On recadre au contenu, avec une marge de 4 px.
  - Sorties : `footY` = dernière ligne opaque / hauteur ; `colvert.ico` (16, 32, 48, 256) à partir du haut de `front.png`.
- [ ] **Step 2 : vérifier à l'œil.** Lancer l'outil, puis composer une planche de contrôle (chaque PNG sur fond noir et sur fond blanc) et la regarder. Expected : pas de restes de quadrillage ni de halo crème, le pull blanc est intact, les emotes sont présentes. Sinon, ajuster les seuils, ou boucher les trous du pull (remplissage des zones transparentes entièrement entourées par le personnage).
- [ ] **Step 3 :** dans `Colvert.App.csproj`, déclarer les PNG, `skin.json` et l'ico comme `Resource` ; définir `ApplicationIcon=colvert.ico`.
- [ ] **Step 4 :** commit « extract sprites from Flo's sheet ».

### Task 3 : Monde et plateformes

**Files:**
- Create: `src/Colvert.Core/World/WorldSnapshot.cs`, `src/Colvert.Core/World/PlatformBuilder.cs`
- Test: `tests/Colvert.Tests/PlatformBuilderTests.cs`

**Interfaces:**
- Consumes : `RectI`.
- Produces :
  - `record WindowInfo(long Id, RectI Bounds)` : la liste est **ordonnée du plus haut au plus bas** dans l'empilement.
  - `record MonitorInfo(int Index, RectI Bounds, RectI WorkArea, double Scale)`.
  - `record WorldSnapshot(IReadOnlyList<WindowInfo> Windows, IReadOnlyList<MonitorInfo> Monitors)`.
  - `enum PlatformKind { Floor, WindowTop }`.
  - `record struct Platform(long OwnerId, PlatformKind Kind, int Y, int X1, int X2, int OwnerLeft)`. Pour un sol : `OwnerId = -(monitor.Index + 1)`.
  - `static IReadOnlyList<Platform> PlatformBuilder.Build(WorldSnapshot w, int minWidth = 40)`.

- [ ] **Step 1 :** tests.
  - `Floor_per_monitor_at_workarea_bottom` : 2 écrans → 2 sols, `Y == WorkArea.Bottom`, X couvrant `WorkArea`.
  - `Window_top_is_platform` : une fenêtre (100,200,500,600) → plateforme `Y=200, X1=100, X2=500`.
  - `Occluded_part_is_removed` : la fenêtre A (100,200,500,600) est sous B (300,150,700,400) → la plateforme de A est `[100,300]` seulement.
  - `Fully_occluded_top_is_dropped`.
  - `Segment_narrower_than_min_is_dropped`.
  - `Top_outside_every_workarea_is_dropped` : fenêtre maximisée avec `Top` < `WorkArea.Top`.
  - `Floor_on_monitor_with_negative_coordinates` : écran `(-1920,0,0,1080)`.
- [ ] **Step 2 : vérifier qu'ils échouent** (CI). Expected : erreurs de compilation ou FAIL.
- [ ] **Step 3 :** implémenter `Build`. Pour chaque fenêtre i, on part de l'intervalle `[L,R]` à `y=T`. On soustrait les intervalles `[Lj,Rj]` des fenêtres j au-dessus (j < i) telles que `Tj <= T < Bj`. On garde les morceaux de largeur ≥ `minWidth` dont `T` est dans la `WorkArea` (`Top < T < Bottom`) d'au moins un écran. On ajoute les sols.
- [ ] **Step 4 : vérifier.** Pousser. Expected : PASS.
- [ ] **Step 5 :** commit.

### Task 4 : Physique

**Files:**
- Create: `src/Colvert.Core/Physics/PhysicsEngine.cs`
- Test: `tests/Colvert.Tests/PhysicsEngineTests.cs`

**Interfaces:**
- Consumes : `Platform`, `MonitorInfo`.
- Produces :
  - `class Body { double X; double Y /*pieds*/; double Vx; double Vy; bool Grounded; long? StandingOn; int AnchorDx; bool Held; }`
  - `record PhysicsParams(double Gravity = 2200, double MaxFall = 2500, double AirDrag = 0.6, double Restitution = 0, double GroundFriction = 1.0)` : valeurs à 100 %, multipliées par `scale`.
  - `record struct StepResult(bool Landed, double ImpactSpeed, bool LostSupport, bool Rescued)`.
  - `static StepResult PhysicsEngine.Step(Body b, IReadOnlyList<Platform> ps, IReadOnlyList<MonitorInfo> ms, PhysicsParams p, double dt)`.

- [ ] **Step 1 :** tests.
  - `Falls_under_gravity` : non posé, `dt=0.1` → `Vy == 220`, `Y` augmente.
  - `Lands_on_platform_crossed_this_step` : `Landed`, `Y == p.Y`, `Vy == 0`, `StandingOn == OwnerId`.
  - `Does_not_land_when_moving_up`.
  - `Rides_platform_that_moves` : la plateforme passe de Y=200 à 250 et `OwnerLeft` de 100 à 160 → corps à Y=250, X décalé de +60.
  - `Falls_when_platform_disappears` : `LostSupport`, `Grounded == false`.
  - `Bounces_when_restitution_set` : `Restitution=0.6`, impact 1000 → `Vy == -600`.
  - `Held_body_is_not_moved`.
  - `Body_outside_all_monitors_is_rescued` : X dans aucun écran → replacé en haut du `WorkArea` le plus proche, `Rescued`.
  - `Horizontal_clamped_to_monitor_edges`.
- [ ] **Step 2 : vérifier qu'ils échouent** (CI).
- [ ] **Step 3 :** implémenter `Step`.
  - Posé : chercher une plateforme de même `OwnerId` dont `[X1,X2]` contient `OwnerLeft + AnchorDx`. Si trouvée, `X = OwnerLeft + AnchorDx`, `Y = p.Y`. Sinon, `LostSupport`.
  - En l'air : gravité, plafonnée à `MaxFall`, puis atterrissage sur la plateforme la plus haute croisée (`Yprev <= p.Y <= Ynew`, X dans `[X1,X2]`) ; mise à jour de `AnchorDx`.
  - Bords des écrans : rebond ou blocage selon `Restitution`.
  - Sauvetage si `X` ou `Y` sort de tous les écrans.
- [ ] **Step 4 : vérifier.** Pousser. Expected : PASS.
- [ ] **Step 5 :** commit.

### Task 5 : Jauges et humeur

**Files:**
- Create: `src/Colvert.Core/Needs/Needs.cs`, `src/Colvert.Core/Needs/NeedsEngine.cs`, `src/Colvert.Core/Mood/MoodResolver.cs`
- Test: `tests/Colvert.Tests/NeedsEngineTests.cs`, `tests/Colvert.Tests/MoodResolverTests.cs`

**Interfaces:**
- Produces :
  - `class Needs { double Satiety, Energy, Happiness, Fun; }`, valeurs neuves 80, 80, 70, 70.
  - `record struct NeedsContext(bool UserActive, bool CaredRecently, bool Asleep)` : `CaredRecently` = soin dans les 10 dernières minutes.
  - `static void NeedsEngine.Tick(Needs n, TimeSpan dt, NeedsContext c)`.
  - `static void NeedsEngine.ApplyOffline(Needs n, TimeSpan elapsed)`.
  - `enum FoodKind { Apple, Cookie, Cake }`.
  - `static void Feed(Needs, FoodKind)`, `Pet(Needs)`, `Click(Needs)`, `BallKick(Needs)`, `ClickSpam(Needs)`.
  - `enum Mood { Sulking, Asleep, Sleepy, Hungry, Bored, Happy, Sad, Neutral }`.
  - `record struct MoodFlags(bool Asleep, bool Sulking)`.
  - `static Mood MoodResolver.Resolve(Needs n, MoodFlags f)`.

- [ ] **Step 1 :** tests (valeurs de la spec, section 6).
  - `Satiety_drops_10_per_hour`.
  - `Energy_drops_6_awake_and_gains_25_asleep`.
  - `Fun_drops_12_when_user_active_and_not_cared_else_3`.
  - `Happiness_moves_10_percent_toward_mean_per_hour`.
  - `Never_below_10_never_above_100`.
  - `Feed_values` : Apple +25, Cookie +30, Cake +40 de Satiety ; +10 de Happiness.
  - `Pet` : Fun +10, Happiness +5. `Click` : Fun +3. `BallKick` : Fun +6. `ClickSpam` : Happiness −5.
  - `Offline_counts_25_percent_capped_48h` : 10 jours hors ligne = même résultat que `Tick` de 12 h avec `(false, false, true)`.
  - `Negative_offline_elapsed_is_noop`.
  - Mood, priorités de la spec : `Sulking > Asleep > Sleepy(E<20) > Hungry(S<25) > Bored(F<30) > Happy(H>75) > Sad(H<30) > Neutral`, un test par seuil.
- [ ] **Step 2 : vérifier qu'ils échouent** (CI).
- [ ] **Step 3 :** implémenter. Ordre dans `Tick` : usure linéaire par heure, puis dérive du bonheur `H += (moyenne(S,E,F) − H) × 0.10 × heures`, puis bornage [10, 100].
- [ ] **Step 4 : vérifier.** PASS.
- [ ] **Step 5 :** commit.

### Task 6 : Cerveau, poses, animation procédurale

**Files:**
- Create: `src/Colvert.Core/Behavior/BehaviorBrain.cs`, `src/Colvert.Core/Behavior/PoseResolver.cs`, `src/Colvert.Core/Animation/ProceduralAnimator.cs`
- Test: `tests/Colvert.Tests/BehaviorBrainTests.cs`, `PoseResolverTests.cs`, `ProceduralAnimatorTests.cs`

**Interfaces:**
- Consumes : `Mood`, `Body`.
- Produces :
  - `enum PetState { Idle, Walking, Sitting, Sleeping, Falling, Held, Surprised, Petted, Sulking, GoingToTarget, Eating, ChasingBall }`.
  - `enum Pose { Front, Profile, Back, ThreeQuarter, Joy, Angry, Love, Sad, Surprised, Laugh, Walk, Wave, Sleep, Think }`.
  - `record struct BrainInput(Mood Mood, bool Grounded, bool Held, double? TargetX, bool TargetIsBall, double PetX, double PlatformX1, double PlatformX2, bool CursorNear, double CursorX, double Scale)`.
  - `record struct BrainOutput(PetState State, double DesiredVx, int Facing /* -1 gauche, +1 droite */)`.
  - `class BehaviorBrain(Random rng)` avec :
    - `BrainOutput Update(BrainInput i, double dt)` ;
    - `void Trigger(PetState s, double seconds)` : réactions imposées (surprise, caresse, bouderie, manger) ;
    - `PetState State { get; }` ; `double StateTime { get; }`.
  - `static Pose PoseResolver.Resolve(PetState s, Mood m, bool cursorNear, double t)`.
  - `record struct AnimTransform(double OffsetY, double ScaleX, double ScaleY, double RotationDeg)`.
  - `static AnimTransform ProceduralAnimator.Compute(PetState s, double t, double stateTime, double sinceLanding)` : sortie à 100 %, `ScaleX` sans le miroir de direction.

- [ ] **Step 1 :** tests.
  - Cerveau :
    - `Held_overrides_everything`.
    - `Not_grounded_is_Falling`.
    - `Asleep_mood_sleeps`.
    - `Idle_then_walks_within_platform_bounds` : avec un seed fixe, au bout de 10 s il a marché, et X reste dans `[X1+20, X2−20]` (il fait demi-tour aux bords).
    - `Walking_speed_is_60_px_s_times_scale`.
    - `GoingToTarget_walks_at_double_speed_toward_target_and_stops_within_20px`.
    - `Trigger_holds_state_for_duration`.
  - Poses : `Walking → Profile`, `Sleeping → Sleep`, `Petted → Love`, `Surprised → Surprised`, `Sulking → Sad`, `Idle` + `Happy` → `Joy`, `Idle` + `Hungry` → `Sad`, `Idle` + curseur proche → `ThreeQuarter`, `Eating → Joy`, `Idle` neutre alterne `Front` et parfois `Think` (déterministe selon `t`).
  - Animation :
    - `Walk_bobs_4px_at_4Hz_and_tilts_4deg`.
    - `Idle_breathes_scaleY_within_0_98_1_02`.
    - `Landing_squash_1_2_by_0_8_recovers_after_150ms`.
- [ ] **Step 2 : vérifier qu'ils échouent** (CI).
- [ ] **Step 3 :** implémenter. Durées, choix de Claude :
  - Idle 3–8 s puis, au hasard : Walking 4–10 s (60 %), Sitting 10–30 s (25 %), Idle (15 %).
  - Sitting utilise la pose `Front` et réduit la respiration.
  - Pas de saut vers les fenêtres à l'étape 1 (débloqué au niveau 3, étape 2).
- [ ] **Step 4 : vérifier.** PASS.
- [ ] **Step 5 :** commit.

### Task 7 : Lecture de la souris

**Files:**
- Create: `src/Colvert.Core/Interaction/CursorTracker.cs`
- Test: `tests/Colvert.Tests/CursorTrackerTests.cs`

**Interfaces:**
- Produces :
  - `enum CursorEvent { None, Petting, Rush, ClickSpam }`.
  - `class CursorTracker` avec :
    - `CursorEvent Update(double x, double y, double t, RectD pet, double scale)` ;
    - `CursorEvent RegisterClick(double t)` ;
    - `bool IsNear` : curseur à moins de 300 px du centre ;
    - `(double vx, double vy) Velocity` : moyenne des 100 dernières ms.
  - `record struct RectD(double Left, double Top, double Right, double Bottom)`.

- [ ] **Step 1 :** tests.
  - `Slow_hover_for_1_5s_fires_Petting_then_every_1_5s` : vitesse < 300 px/s au-dessus de Colvert.
  - `Fast_hover_does_not_pet`.
  - `Rush_fires_when_speed_over_2500_within_150_and_approaching`, avec un délai de 2 s avant de pouvoir recommencer.
  - `Six_clicks_in_3s_fires_ClickSpam_once`.
  - `Velocity_averages_last_100ms`.
- [ ] **Step 2 : vérifier qu'ils échouent** (CI).
- [ ] **Step 3 :** implémenter avec un historique des positions horodatées (garder les 500 dernières ms).
- [ ] **Step 4 : vérifier.** PASS.
- [ ] **Step 5 :** commit.

### Task 8 : Sauvegarde

**Files:**
- Create: `src/Colvert.Core/Save/SaveData.cs`, `src/Colvert.Core/Save/SaveStore.cs`
- Test: `tests/Colvert.Tests/SaveStoreTests.cs`

**Interfaces:**
- Consumes : `Needs`.
- Produces :
  - `record SaveData { int Version = 1; string? Nickname; DateTime BirthUtc; DateTime LastSeenUtc; NeedsDto Needs; bool DoNotDisturb; }`.
  - `record NeedsDto(double Satiety, double Energy, double Happiness, double Fun)`.
  - `class SaveStore(string directory)` avec :
    - `SaveData LoadOrCreate(DateTime nowUtc)` ;
    - `void Save(SaveData d)`.
  - Chemin par défaut fourni par App : `Environment.GetFolderPath(SpecialFolder.ApplicationData)/Colvert`.

- [ ] **Step 1 :** tests (répertoire temporaire).
  - `Roundtrip`.
  - `Missing_file_creates_new_with_birth_now`.
  - `Corrupt_save_falls_back_to_bak`.
  - `Corrupt_save_and_bak_creates_new`.
  - `Empty_file_is_treated_as_corrupt`.
  - `Save_keeps_previous_as_bak`.
  - `Save_never_leaves_partial_file` : `save.json` reste lisible et le `.tmp` est supprimé après coup.
- [ ] **Step 2 : vérifier qu'ils échouent** (CI).
- [ ] **Step 3 :** implémenter.
  - Écriture : `save.json.tmp`, puis `File.Replace(tmp, save, bak)` si `save.json` existe, sinon `File.Move`.
  - Lecture : `System.Text.Json` ; toute exception ou un `null` = fichier corrompu.
- [ ] **Step 4 : vérifier.** PASS.
- [ ] **Step 5 :** commit.

### Task 9 : Capteurs Windows et politique de visibilité

**Files:**
- Create: `src/Colvert.App/Win32/Native.cs`, `src/Colvert.App/Win32/WindowSensor.cs`, `src/Colvert.App/Win32/SystemState.cs`, `src/Colvert.App/VisibilityPolicy.cs`
- Test: `tests/Colvert.Tests/VisibilityPolicyTests.cs`

**Interfaces:**
- Consumes : `WorldSnapshot`, `WindowInfo`, `MonitorInfo`, `RectI`.
- Produces :
  - `class WindowSensor(Func<IntPtr[]> ownWindows) { WorldSnapshot Capture(); }`.
  - `static class SystemState` :
    - `NotificationState QueryNotificationState()` ;
    - `bool ForegroundCoversItsMonitor()` ;
    - `TimeSpan IdleTime()` ;
    - `(int x, int y) CursorPos()` ;
    - `string? ForegroundProcessName()` (utilisé à l'étape 3).
  - `enum NotificationState { Normal, Busy, FullscreenD3D, Presentation, Other }`.
  - `static bool VisibilityPolicy.ShouldHide(bool doNotDisturb, NotificationState s, bool fgCoversMonitor)`.

- [ ] **Step 1 :** tests.
  - `Hides_on_dnd`.
  - `Hides_on_Busy_FullscreenD3D_Presentation`.
  - `Hides_when_foreground_covers_monitor`.
  - `Shows_otherwise`.
  - `Hides_on_fullscreen_regardless_of_state` : la fonction ne prend pas l'état de Colvert ; on documente par ce test que tenu ou en chute, il se cache aussi.
- [ ] **Step 2 : vérifier qu'ils échouent** (CI).
- [ ] **Step 3 :** `Native.cs` : P/Invoke de
  - `EnumWindows`, `IsWindowVisible`, `IsIconic`, `GetWindowTextLength`, `GetWindowLongPtr` (`GWL_EXSTYLE`, `WS_EX_TOOLWINDOW`), `GetClassName` ;
  - `DwmGetWindowAttribute` (`DWMWA_CLOAKED`=14, `DWMWA_EXTENDED_FRAME_BOUNDS`=9) ;
  - `EnumDisplayMonitors`, `GetMonitorInfo`, `GetDpiForMonitor` ;
  - `SHQueryUserNotificationState`, `GetForegroundWindow`, `MonitorFromWindow`, `GetLastInputInfo`, `GetCursorPos` ;
  - `SetWindowPos`, `SetWindowLongPtr`, `RegisterHotKey`, `UnregisterHotKey`, `GetWindowThreadProcessId`.
- [ ] **Step 4 :** `WindowSensor.Capture`.
  - Garder les fenêtres dans l'ordre d'`EnumWindows` : visibles, non réduites, non masquées, avec un titre, sans `WS_EX_TOOLWINDOW`, ni les nôtres, ni les classes `Progman`, `WorkerW`, `Shell_TrayWnd`.
  - Bornes : `EXTENDED_FRAME_BOUNDS`.
  - `Scale = dpi/96`.
- [ ] **Step 5 :** `ForegroundCoversItsMonitor`. Le rect de la fenêtre au premier plan doit être ⊇ des bornes de son écran, en excluant les classes du shell.
- [ ] **Step 6 : vérifier.** Pousser. Expected : PASS et compilation d'App OK.
- [ ] **Step 7 :** commit.

### Task 10 : La fenêtre de Colvert et la boucle

**Files:**
- Create: `src/Colvert.App/Skins/SkinLoader.cs`, `src/Colvert.App/PetWindow.xaml(.cs)`, `src/Colvert.App/GameLoop.cs`
- Modify: `src/Colvert.App/App.xaml.cs`
- Test: `tests/Colvert.Tests/SkinLoaderTests.cs`

**Interfaces:**
- Consumes : tout ce qui précède.
- Produces :
  - `record SkinPose(IReadOnlyList<BitmapSource> Frames, double FootY)`.
  - `class Skin { SkinPose Get(Pose p); bool ProfileFacesLeft; }`.
  - `static Skin SkinLoader.LoadEmbedded(string name = "defaut")`.
  - `class PetWindow : Window` avec :
    - `void Place(double feetX, double feetY, double scale)` : pixels physiques, via `SetWindowPos` ;
    - `void Render(Pose p, AnimTransform t, int facing)` ;
    - les événements `Grabbed`, `Released(vx, vy)`, `Clicked`, `RightClicked`.
  - `class GameLoop` avec `Start()`, `Stop()`, `GameLoop.Current` ; l'état courant est exposé pour la tâche 11.

- [ ] **Step 1 :** test `Embedded_skin_has_all_14_poses_and_footY_in_0_5_1` (charge le skin, pour chaque `Pose`, au moins une image).
- [ ] **Step 2 : vérifier qu'il échoue** (CI).
- [ ] **Step 3 :** `SkinLoader`. Lit `skin.json` par URI `pack://application:,,,/skins/{name}/…`, images gelées (`Freeze`).
- [ ] **Step 4 :** `PetWindow`.
  - Fenêtre : `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`, `Topmost`, `ShowInTaskbar=False`, `ShowActivated=False`.
  - Dans `SourceInitialized` : ajouter `WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE` au style.
  - Taille : 160×160 DIP.
  - Contenu : un `Image` en bas au centre, `RenderTransform` = Scale (miroir × animation) + Rotate + Translate, `RenderTransformOrigin` aux pieds.
  - Hauteur affichée de 110 DIP.
  - Souris :
    - clic gauche + déplacement > 6 px → `Grabbed` (capture de la souris) ; relâché → `Released` avec la vitesse du `CursorTracker`, plafonnée à 3000 px/s ;
    - clic sans déplacement → `Clicked` ;
    - clic droit → `RightClicked`.
  - Réaffirmer `HWND_TOPMOST` chaque seconde (`SWP_NOACTIVATE|SWP_NOMOVE|SWP_NOSIZE`).
- [ ] **Step 5 :** `GameLoop`, avec des `DispatcherTimer` :
  - 33 ms : physique, cerveau, souris, rendu ;
  - 100 ms : capteur et plateformes ;
  - 1 s : jauges et visibilité ;
  - 60 s : sauvegarde.

  Règles :
  - Tenu : `Body.Held`, position = curseur.
  - Atterrissage : `sinceLanding = 0`.
  - `Rush` : `Trigger(Surprised, 0.8)` + petit saut (`Vy = −500 × scale`).
  - `Petting` : `Trigger(Petted, 1.5)` + `NeedsEngine.Pet`.
  - `Clicked` : `NeedsEngine.Click`.
  - `ClickSpam` : `Trigger(Sulking, 120)` + `NeedsEngine.ClickSpam`.
  - Caché : la fenêtre est masquée, la boucle physique est en pause ; à la réapparition, Colvert est reposé au sol de l'écran principal.
  - `UserActive` = inactivité < 60 s.
- [ ] **Step 6 :** `App.OnStartup`.
  - Charger la sauvegarde et appliquer le temps hors ligne.
  - Premier lancement : Colvert tombe du haut de l'écran principal.
  - Démarrer la boucle.
  - Sauvegarder à `Exit` et `SessionEnding`.
  - Instance unique via `Mutex("Colvert.SingleInstance")`.
- [ ] **Step 7 : vérifier.** Pousser. Expected : CI verte. Test manuel de Flo, checklist dans `LISEZMOI.md` : il tombe, marche lentement, se tient sur une fenêtre, la suit quand on la déplace, tombe quand on la ferme, se laisse attraper et lancer, réagit au survol lent. Le focus clavier ne bouge jamais.
- [ ] **Step 8 :** commit.

### Task 11 : Nourriture, balle, menus, Ne pas déranger, livraison

**Files:**
- Create: `src/Colvert.App/Props/PropWindow.cs`, `src/Colvert.App/Props/Food.cs`, `src/Colvert.App/Props/Ball.cs`, `src/Colvert.App/Shell/TrayMenu.cs`, `src/Colvert.App/Shell/Hotkey.cs`, `LISEZMOI.md`
- Modify: `src/Colvert.App/GameLoop.cs`

**Interfaces:**
- Consumes : `PhysicsEngine`, `BehaviorBrain.Trigger`, `NeedsEngine.Feed/BallKick`, `VisibilityPolicy`.
- Produces :
  - `class PropWindow : Window` : même style transparent et non activable que `PetWindow`, plus un `Body` et un `PhysicsParams`.
  - `Food(FoodKind)` : dessin vectoriel XAML (pomme, cookie, part de gâteau) de 36 DIP.
  - `Ball` : balle de 32 DIP, `Restitution 0.6`, attrapable et lançable comme Colvert.
  - `TrayMenu` : `NotifyIcon` (icône `colvert.ico`, info-bulle « Colvert ») et un `ContextMenuStrip`, partagé avec le clic droit sur Colvert.
  - `Hotkey` : `RegisterHotKey(Ctrl+Alt+C)` via `HwndSource` ; déclenche `ToggleDoNotDisturb`.

- [ ] **Step 1 :** le menu, textes exacts :
  - « Nourrir » ▸ « Pomme » / « Cookie » / « Part de gâteau » ;
  - « Jouer à la balle » ;
  - séparateur ;
  - « Ne pas déranger (Ctrl+Alt+C) » (case à cocher) ;
  - « Quitter ».
- [ ] **Step 2 :** nourriture.
  - L'aliment apparaît en haut de l'écran courant, à X = Colvert ± 150–300 px, et tombe.
  - Une fois posé : `GoingToTarget`. Dans les 20 px : `Trigger(Eating, 2)`, puis `Feed`, puis l'aliment disparaît.
  - Un seul aliment à la fois.
- [ ] **Step 3 :** balle.
  - Pendant que la balle existe : `ChasingBall`.
  - Contact à moins de 30 px : la balle repart avec `Vx = ±(400..800)`, `Vy = −(400..700)` × scale, et `BallKick` (les 5 premiers coups seulement).
  - La balle disparaît après 60 s sans contact, ou sur clic droit.
- [ ] **Step 4 :** Ne pas déranger. Le raccourci et le menu basculent `SaveData.DoNotDisturb`, qui est sauvegardé ; la case à cocher se met à jour. Si l'enregistrement du raccourci échoue (déjà pris), le menu fonctionne quand même.
- [ ] **Step 5 :** `LISEZMOI.md` en français simple :
  - télécharger depuis la page *Releases* ;
  - lancer, puis passer l'avertissement SmartScreen (« Informations complémentaires » → « Exécuter quand même ») ;
  - quitter depuis l'icône près de l'horloge ;
  - où est la sauvegarde ;
  - la checklist de test de l'étape 1.
- [ ] **Step 6 : vérifier.** Pousser le tag `v0.1.0`. Expected : workflow vert et *Release* `v0.1.0` avec `Colvert.exe`. Flo suit la checklist.
- [ ] **Step 7 :** commit « étape 1 : il vit ».

---

## Esquisse des étapes suivantes (plans détaillés écrits le moment venu)

**Étape 2, « Il a du caractère »** :
- `Friendship` (points, 10 niveaux, déblocages) et `Grudge` (rancune) dans Core.
- `AttentionEngine` : pression et 3 paliers. Saut vers les fenêtres (niveau 3). « Collé à la vitre ».
- Le coin et la punition.
- `BubbleWindow` (crème `#FFF8E7`, étiquette « Colvert », 30 car/s).
- `Babble.Synthesize(string text, VoiceParams v) -> byte[] wav`.
- `dialogues.json` généré depuis `docs/dialogues-colvert.md`, `DialoguePicker` (anti-répétition des histoires).
- Premier lancement avec le surnom.
- Fenêtre « Fiche de Colvert ».

**Étape 3, « Les petits plus »** :
- Horloge (saluts, sommeil de nuit, réveil grognon).
- Applis de musique et danse, « lit par-dessus l'épaule ».
- Cadeaux et collection, lettres, anniversaires, saison.
- Mode taquin (désactivé par défaut).
- Réglages : taille, son, volume, raccourci, lancement au démarrage (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
