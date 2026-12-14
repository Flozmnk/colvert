# Colvert — Étape 2 « Il a du caractère » : plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** Colvert parle (bulle + babillage), raconte sa vie, réclame de l'attention en 3 paliers, peut être occupé ou mis au coin, gagne de l'amitié en cœurs qui débloque des comportements, et a sa fiche.

**Architecture :** comme l'étape 1. La logique pure (amitié, rancune, attention, saut, voix, dialogues, sauvegarde v2, cerveau) va dans `Colvert.Core` et est testée. Les fenêtres (bulle, surnom, fiche, coin), le son et l'orchestration vont dans `Colvert.App`.

**Tech Stack :** identique à l'étape 1. Son : WAV en mémoire lu par `System.Media.SoundPlayer`.

**Spec :** `docs/superpowers/specs/2026-12-14-colvert-design.md` (sections 5.1, 5.3, 5.6–5.8, 7), `docs/dialogues-colvert.md`.

## Global Constraints

Celles de l'étape 1 s'appliquent toujours, plus :

- **Bulle** : fond crème `#FFF8E7`, étiquette « Colvert » en pastille orangée, au plus 2 lignes (~70 caractères), au plus une bulle spontanée toutes les 3 min (sauf pot-de-colle, réaction à Flo, événement).
- **Pot-de-colle** :
  - jamais en plein écran ni en Ne pas déranger, ni dans les 15 min qui suivent un soin ;
  - paliers à 5, 10 et 20 min de pression ;
  - la rancune accélère la pression.
- **Punition** :
  - 5 min au coin (pose Dos), puis 20 min de bouderie ;
  - Bonheur −20, Amitié −10, Rancune +30 ;
  - la rancune baisse de 10 par jour et de 2 par soin.
- **Amitié** : 10 niveaux. Niveau 2 = s'asseoir sur les fenêtres, 3 = sauter sur les fenêtres (4 à 7 : étape 3).
- **Mode taquin** (pousser les fenêtres) : **pas à cette étape**.
- **Textes** : uniquement ceux de `docs/dialogues-colvert.md`, plus les quelques répliques ajoutées ici. Aucun texte ni son d'Animal Crossing.

## Review Focus

1. **Flo tape pendant qu'une bulle apparaît** : la bulle ne prend jamais le focus. Seule la fenêtre du surnom, au premier lancement, le prend. Tâche 8 (`BubbleWindow` en `WS_EX_NOACTIVATE`), vérifié par la checklist.
2. **Fenêtre au premier plan maximisée, ou bureau vide, au palier 2** : le saut est impossible ou inutile, il reste au comportement du palier 1. Tâche 3 (`Jump_too_high_returns_null`) et tâche 9.
3. **Sauvegarde de l'étape 1 relue par l'étape 2** : jauges et surnom conservés, nouveaux champs à leur valeur par défaut. Tâche 6 (`Loads_v1_save`).
4. **Texte vide, accents, emoji ou ponctuation seule dans la voix** : pas d'exception, durée bornée. Tâche 4 (`Handles_accents_emoji_and_empty`).
5. **Toutes les histoires déjà racontées dans les 3 derniers jours** : aucune histoire, il dit une pensée à la place. Tâche 5 (`No_story_when_all_told_recently`).

---

### Task 1 : Amitié et rancune
**Files :** `src/Colvert.Core/Bond/Friendship.cs`, `src/Colvert.Core/Bond/Grudge.cs`, `tests/Colvert.Tests/FriendshipTests.cs`, `GrudgeTests.cs`

**Interfaces :**
- `enum BondEvent { Pet, Feed, BallKick, Click, TimeTogether, Punish }`
- `enum Feature { SitOnWindows = 2, JumpToWindows = 3, Gifts = 4, Dance = 5, Letters = 6, Teasing = 7 }`
- `class Friendship { double Points; int Level; double ProgressToNext /*0..1*/; int Apply(BondEvent e, DateTime now) /* renvoie le gain effectif */; bool Has(Feature f); static int LevelFor(double points); }`
- `class Grudge { double Value; void Punish(); void Care(); void Decay(TimeSpan elapsed); double PressureFactor /* 1 + Value/50, max 3 */; }`

- [ ] **Tests.**
  - Seuils cumulés `[0, 50, 120, 220, 350, 520, 730, 1000, 1350, 1800]` pour les niveaux 1 à 10.
  - Gains : Pet +2 (plafond 20/h), Feed +5, BallKick +2, Click +1 (plafond 10/h), TimeTogether +1, Punish −10 ; les points ne descendent jamais sous 0.
  - `Has(Feature)` vrai à partir de son niveau.
  - Rancune : +30 par punition, bornée [0, 100], −2 par soin, −10 par jour, `PressureFactor` de 1 à 3.
- [ ] **Code**, puis pousser : CI verte. Commit.

### Task 2 : Moteur d'attention
**Files :** `src/Colvert.Core/Attention/AttentionEngine.cs`, `tests/Colvert.Tests/AttentionEngineTests.cs`

**Interfaces :**
- `record struct AttentionInput(double Fun, bool UserActive, bool Blocked /*plein écran, Ne pas déranger, caché*/, TimeSpan SinceCare, double PressureFactor)`
- `class AttentionEngine { double Pressure /*secondes*/; int Level /*0..3*/; void Tick(AttentionInput i, TimeSpan dt); void Reset(); }`

- [ ] **Tests.**
  - La pression ne monte que si `Fun < 35`, Flo actif, rien ne bloque et `SinceCare ≥ 15 min` ; vitesse = `dt × PressureFactor`.
  - Paliers : 300 s → 1, 600 s → 2, 1200 s → 3.
  - Retour à 0 si `Fun ≥ 35`, si `Blocked`, ou si `SinceCare < 15 min`.
  - Si Flo est inactif, la pression reste figée.
  - `Reset` remet à 0.
- [ ] **Code**, puis CI. Commit.

### Task 3 : Planificateur de saut
**Files :** `src/Colvert.Core/Physics/JumpPlanner.cs`, `tests/Colvert.Tests/JumpPlannerTests.cs`

**Interfaces :** `static (double vx, double vy)? JumpPlanner.Plan(double x0, double y0, double x1, double y1, double gravity, double maxHeight, double clearance)`
- Sommet du saut = `min(y0, y1) − clearance`.
- `vy = −√(2·g·h)`, durée = montée + descente jusqu'à `y1`, `vx = dx / durée`.
- Renvoie null si `h > maxHeight`.

- [ ] **Tests.**
  - `Simulated_jump_lands_on_target_platform` : `PhysicsEngine.Step` avec `AirDrag = 0`, il atterrit sur la plateforme visée, à ±12 px en X.
  - `Jump_too_high_returns_null`.
  - `Jump_down_is_possible`.
- [ ] **Code**, puis CI. Commit.

### Task 4 : La voix babillée
**Files :** `src/Colvert.Core/Voice/Babble.cs`, `tests/Colvert.Tests/BabbleTests.cs`

**Interfaces :**
- `record VoiceParams(double BasePitch = 200, double SyllableSeconds = 0.062, double Volume = 0.7, int SampleRate = 22050)` : voix de paresseux, grave et lente.
- `enum VowelClass { A, E, I, O, U }`
- `record struct Syllable(int CharIndex, double Start, double Duration, double Pitch, VowelClass Vowel, double Gain, bool Silent)`
- `static IReadOnlyList<Syllable> Babble.Plan(string text, VoiceParams v)` : une syllabe par caractère.
  - Lettre : `SyllableSeconds`.
  - Espace : 40 ms, silencieux.
  - `,` : 120 ms, silencieux.
  - `.`, `!`, `?`, `…` : 220 ms, silencieux.
  - Autre symbole : 30 ms, silencieux.
- `static byte[] Babble.ToWav(IReadOnlyList<Syllable> plan, VoiceParams v)` : PCM 16 bits mono.

- [ ] **Tests.**
  - `One_syllable_per_char_with_monotonic_starts`.
  - `Spaces_and_punctuation_are_silent_pauses`.
  - `Question_raises_pitch_of_last_3_syllables` : +12 %.
  - `Exclamation_is_louder_and_higher` : gain ×1,2 et pitch +8 % sur la phrase qui se termine par « ! ».
  - `Wav_header_is_valid` : RIFF/WAVE, 22050 Hz, mono, 16 bits, taille des données = 2 × nombre d'échantillons.
  - `Handles_accents_emoji_and_empty` : « héhéhé 🦆 », « … », chaîne vide → pas d'exception, durée ≤ 15 s.
  - `Same_text_same_audio` : déterministe.
- [ ] **Code.**
  - Hauteur par lettre : `BasePitch × 2^(((code % 7) − 3) / 24)`, plus une petite variation déterministe de ±3 % (hachage du texte et de l'indice).
  - Glissando de −5 % sur chaque syllabe.
  - Timbre : harmoniques jusqu'à 4000 Hz, chacune pondérée par deux formants (F1, F2) de la voyelle.
  - Formants : a (800, 1200), e (500, 1900), i (300, 2300), o (500, 900), u (320, 800). Une consonne prend une voyelle fixe selon la lettre.
  - Enveloppe : attaque 6 ms, maintien, chute 40 %.
  - Normalisation au volume.
  - CI, puis commit.

### Task 5 : Banque de dialogues
**Files :** `tools/build_dialogues.py`, `src/Colvert.Core/Dialogue/dialogues.json` (EmbeddedResource), `src/Colvert.Core/Dialogue/DialogueBank.cs`, `src/Colvert.Core/Dialogue/DialoguePicker.cs`, `tests/Colvert.Tests/DialogueTests.cs`

**Interfaces :**
- `class DialogueBank { IReadOnlyList<string> Lines(string category); IReadOnlyList<IReadOnlyList<string>> Stories; static DialogueBank LoadDefault(); }`
- Catégories :
  - `intro`, `stories`, `thoughts`, `pester1`, `pester2`, `pester3` ;
  - `hungry`, `sleepy`, `petted`, `fed_apple`, `fed_cookie`, `fed_cake`, `fed_any`, `ball` ;
  - `click`, `click_spam`, `grabbed`, `woken`, `corner`, `sulk`, `reconcile` ;
  - `morning`, `noon`, `afternoon`, `evening`, `night`, `return`, `return_long` ;
  - `music`, `typing`, `winter`, `newyear`, `birthday_user`, `birthday_pet`, `gift`, `letters` ;
  - `level_up` (nouvelle).
- `class DialoguePicker(DialogueBank bank, Random rng, Func<string?> nickname)` avec :
  - `string Pick(string category)` : évite les 3 dernières répliques de la catégorie ;
  - `IReadOnlyList<string>? NextStory(IDictionary<int, DateTime> told, DateTime now)` : histoire pas racontée depuis 3 jours, et note la date ;
  - `string Fill(string line)` : `{surnom}` → surnom, ou « toi » s'il est absent.

- [ ] **Tests.**
  - `Bank_has_every_category_and_16_stories`.
  - `No_line_longer_than_90_chars` : une bulle ≈ 2 lignes.
  - `Pick_avoids_last_3`.
  - `Fill_replaces_nickname_or_toi`.
  - `NextStory_skips_recent_and_records`.
  - `No_story_when_all_told_recently`.
- [ ] **Code.**
  - `build_dialogues.py` lit `docs/dialogues-colvert.md` par ses titres et écrit le JSON.
  - Ajouter 4 répliques `level_up` originales.
  - Les phrases trop longues (> 90 caractères) sont coupées en deux bulles au moment de la génération.
  - CI, puis commit.

### Task 6 : Sauvegarde v2
**Files :** modifier `src/Colvert.Core/Save/SaveData.cs` ; `tests/Colvert.Tests/SaveStoreTests.cs`

**Interfaces :** `SaveData` gagne :
- `double FriendshipPoints` ;
- `double Grudge` ;
- `Dictionary<int, DateTime> StoriesTold` ;
- `bool VoiceOn = true` ;
- `DateTime? SulkUntilUtc`.

`Version = 2`.

- [ ] **Tests.**
  - `Loads_v1_save` : un JSON v1 littéral → jauges et surnom conservés, `VoiceOn` vrai, amitié 0.
  - `Roundtrip_v2_fields`.
- [ ] **Code**, puis CI. Commit.

### Task 7 : Cerveau, poses, animation (nouveaux états)
**Files :** modifier `BehaviorBrain.cs`, `PoseResolver.cs`, `ProceduralAnimator.cs` et leurs tests

**Interfaces :**
- `PetState` gagne `Cornered`, `Glued`, `Waving`, `Jumping`.
- `BrainInput` gagne `bool OnWindowTop`, `bool CanSitOnWindows` (à la fin, avec valeurs par défaut).
- `Pester` / `GoingToTarget` à vitesse ×1,5 quand `TargetIsPester`. Choix de Claude : on réutilise `TargetX`, et un booléen `TargetIsPester` est ajouté à `BrainInput`.

- [ ] **Tests.**
  - `Jumping_stays_jumping_in_air` (forcé).
  - `Sitting_on_window_requires_level` : avec `OnWindowTop` et sans droit de s'asseoir, il ne choisit jamais Sitting.
  - Poses :
    - `Cornered → Back` ;
    - `Waving → Wave` ;
    - `Jumping → Joy` ;
    - `Glued` alterne `Front`, `Sad`, `Think` selon `t` (cycle de 9 s).
  - Animation :
    - `Glued_floats_3px_at_1Hz` ;
    - `Cornered_breathes_slowly` (amplitude 0,01).
- [ ] **Code**, puis CI. Commit.

### Task 8 : Bulle, voix, surnom, chef d'orchestre de la parole
**Files :** `src/Colvert.App/Speech/BubbleWindow.cs`, `src/Colvert.App/Speech/VoicePlayer.cs`, `src/Colvert.App/Speech/SpeechDirector.cs`, `src/Colvert.App/NicknameWindow.cs`

**Interfaces :**
- `class SpeechDirector`, construit avec `DialoguePicker`, `VoicePlayer` et `Func<(double x, double headY, MonitorInfo? m)> anchor`. Membres :
  - `void Say(string category, bool spontaneous = false)` ;
  - `void SayLines(IReadOnlyList<string> lines)` ;
  - `bool TrySpontaneous(string category)` : délai de 3 min ;
  - `bool Busy` ;
  - `void Tick()` : suit Colvert ;
  - `void Stop()`.
- `BubbleWindow` :
  - transparente et non activable ;
  - un clic fait avancer le texte (écriture complète, ou bulle suivante) ;
  - écriture calée sur `Babble.Plan` (un caractère révélé au début de sa syllabe) ;
  - reste affichée 2,5 s plus 50 ms par caractère ;
  - pour une histoire, passe à la bulle suivante 1,2 s après la fin.
- `NicknameWindow` : la seule fenêtre activable, même style que la bulle, avec une case de texte et un bouton « C'est moi ! ». Elle renvoie le surnom, ou « toi » si on la ferme sans rien taper.

- [ ] **Code, puis vérifier.** CI verte. Le test visuel est dans la checklist.
- [ ] Commit.

### Task 9 : Pot-de-colle, saut, collé à la vitre
**Files :** `src/Colvert.App/Pester.cs` ; modifier `src/Colvert.App/Win32/SystemState.cs` (`RectI? ForegroundWindowBounds(IReadOnlyCollection<IntPtr> own)`) et `GameLoop.cs`

- [ ] **Palier 1.**
  - Cible = centre X de la fenêtre au premier plan, sur le sol ou la plateforme actuelle. Arrivé, `Trigger(Waving, 3)` et `pester1`.
  - Recommence toutes les 40 s.
- [ ] **Palier 2.**
  - Débloqué au niveau 3, sinon on garde le comportement du palier 1.
  - Saut (`JumpPlanner`, `maxHeight = 700 × scale`, `clearance = 60 × scale`, physique sans traînée) vers le haut de la fenêtre active, puis marche jusqu'à son centre et `pester2` toutes les 30 s.
- [ ] **Palier 3.**
  - `Glued` : le corps est attiré vers le centre de la fenêtre active (le curseur le décale de 15 %), physique suspendue, `pester3` toutes les 25 s.
  - Si la fenêtre active change, il la suit.
  - S'il n'y a pas de fenêtre active valable, il reste au palier 1.
- [ ] **Sauts spontanés** (niveau ≥ 3) : toutes les 2 à 4 min, s'il est au repos et posé, 30 % de chance de sauter sur le haut d'une fenêtre visible à sa portée.
- [ ] **Occuper** : nourrir, jouer ou caresser remet l'attention à 0, le décolle de la vitre (il tombe) et compte comme un soin.
- [ ] CI, puis commit.

### Task 10 : Le coin, la punition, la réconciliation
**Files :** `src/Colvert.App/CornerWindow.cs`, `src/Colvert.App/Punishment.cs` ; modifier `GameLoop.cs`

- [ ] **Le coin.**
  - `CornerWindow` : deux petits murs en bois clair formant un coin, et une pancarte « au coin ». 120×96 DIP, en bas à droite de la zone de travail de l'écran principal.
  - Il apparaît quand on attrape Colvert en pot-de-colle (palier ≥ 1) ou par le menu « Au coin ! ».
  - Le fond du coin est une plateforme (`OwnerId = −1000`).
- [ ] **Punition.**
  - Elle se déclenche quand on lâche Colvert dans le coin (pieds à moins de 70 px de son centre), ou par le menu, où il y est déposé d'office.
  - Effets : `Trigger(Cornered, 300)`, réplique `corner`, Bonheur −20, Amitié Punish, `Grudge.Punish()`, attention remise à 0.
  - Toutes les 60 s : « … ».
- [ ] **Après le coin** (ou si Flo le sort plus tôt) : bouderie `Trigger(Sulking, 1200)`, réplique `sulk` quand on clique, `SulkUntilUtc` sauvegardé.
- [ ] **Réconciliation** : le premier soin pendant la bouderie arrête la bouderie et déclenche `reconcile` + Joy.
- [ ] CI, puis commit.

### Task 11 : Amitié branchée, fiche, menu, premier lancement
**Files :** `src/Colvert.App/StatsWindow.cs` ; modifier `GameLoop.cs`, `TrayMenu.cs`, `App.xaml.cs`, `LISEZMOI.md`, `Colvert.App.csproj` (version 0.2.0)

- [ ] **Brancher l'amitié et la parole** :
  - caresse (une réplique `petted` au plus toutes les 30 s), nourriture (`fed_*`), balle (`ball` au lancer), clic (35 % d'histoire si Joyeux, sinon `click`, ou `thoughts` 30 % du temps) ;
  - 5 clics rapides → `click_spam`, attrapé → `grabbed` (30 %) ;
  - temps passé ensemble : +1 toutes les 10 min actives ;
  - niveau gagné : `level_up` + Joy.
- [ ] **Bulles spontanées** : chaque minute, s'il n'y a pas de pot-de-colle, `hungry` ou `sleepy` selon l'humeur, sinon `thoughts` (25 %). Délai de 3 min entre deux bulles spontanées.
- [ ] **Retour de Flo** : après plus de 10 min d'inactivité, `return` ; au démarrage, si la dernière visite date de plus d'un jour, `return_long`.
- [ ] **Premier lancement** : il tombe, puis `intro` lignes 1–3, la fenêtre de surnom, puis `intro` lignes 4–5 avec le surnom.
- [ ] **`StatsWindow`** (Fiche de Colvert), claire et aérée :
  - titre « Colvert », sous-titre « Paresseux · {n} jours avec toi » ;
  - 4 barres arrondies (Ventre, Énergie, Bonheur, Amusement) aux couleurs douces ;
  - 10 cœurs et la progression vers le prochain niveau ;
  - « Amis depuis le {date} » ;
  - mise à jour chaque seconde, déplaçable, bouton ×.
- [ ] **Menu** : ajouter « Fiche de Colvert », « Au coin ! », « Voix de Colvert » (case à cocher).
- [ ] **LISEZMOI** : checklist de l'étape 2.
- [ ] CI verte, puis commit.

## Esquisse de l'étape 3 (inchangée)
Horloge et sommeil de nuit, musique et danse, cadeaux et lettres, anniversaires et saisons, mode taquin, réglages. **Plus : retravail de la fluidité des animations** (rendu synchronisé à l'écran, transitions entre poses, puis images supplémentaires ou marionnette), à la demande de Flo.
