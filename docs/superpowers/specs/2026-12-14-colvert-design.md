# Colvert — compagnon de bureau Windows

*Document de conception — 14 décembre 2026*

## 1. L'intention

Flo veut un petit habitant qui vit sur son bureau Windows, dans l'esprit d'Animal Crossing : un canard nommé **Colvert**, de caractère **paresseux** (gentil, gourmand, dormeur, rêveur, presque jamais méchant), qui parle dans une bulle avec le babillage typique des habitants et finit souvent ses phrases par **« héhéhé »**.

Colvert a sa propre vie : des jauges qui bougent avec le temps réel, une humeur qui en découle, une amitié qui grandit avec Flo. Il se promène sur l'écran, se pose sur les fenêtres ouvertes, réagit au curseur. Quand il s'ennuie, il vient **embêter Flo exprès** en passant devant ce qu'il fait, de plus en plus fort, jusqu'à ce que Flo l'**occupe** (il est content) ou le **punisse** (ça marche tout de suite mais ça abîme leur relation).

Le design du personnage est celui de Flo (planche de 14 poses fournie). Rien ne vient d'Animal Crossing : ni nom, ni phrase, ni son, ni image. L'esprit est imité, pas le contenu.

## 2. Objectifs, non-objectifs, anti-objectifs

**Objectifs**
- Colvert donne l'impression d'être vivant avec des images fixes, grâce à l'animation par le code.
- Il interagit réellement avec Windows : fenêtres comme plateformes, curseur, présence de Flo, heure, applis au premier plan.
- Une boucle de soin satisfaisante : jauges, humeur, amitié en cœurs, déblocages.
- Le mode pot-de-colle et le choix occuper/punir avec conséquences.
- Une ambiance douce et « cosy » façon Animal Crossing : bulle crème, voix babillée, saluts selon l'heure, cadeaux, lettres.

**Non-objectifs (pour l'instant)**
- Animation image par image (le moteur doit pouvoir l'accepter plus tard, sans l'exiger).
- Interface de tenues (seule la structure en dossiers de « skins » est prévue).
- Discussion libre avec une IA, mode en ligne, plusieurs canards, Mac/Linux.

**Anti-objectifs : ce que Colvert ne doit JAMAIS faire (garanties)**
- Colvert vole le focus clavier, interrompt une saisie, ou fait perdre du travail.
- Il ralentit le PC (cible : < 2 % de CPU au repos, < 100 Mo de mémoire).
- Il apparaît pendant un jeu, une vidéo en plein écran ou une présentation.
- La sauvegarde se perd ou se corrompt.
- Colvert meurt, ou une erreur de Flo devient irréversible.
- Ça ressemble à une appli de notifications agaçante plutôt qu'à un petit habitant.

## 3. Contraintes

- Flo n'est pas développeur : il ne lit pas le code, il télécharge un `.exe` et le lance.
- Claude écrit le code sous Linux, sans Windows et sans SDK .NET. **GitHub Actions (runner Windows) sert de compilateur et de banc de test** : chaque envoi compile, lance les tests et produit le `.exe`.
- Le `.exe` n'est pas signé : Windows SmartScreen affichera un avertissement au premier lancement (« Informations complémentaires » → « Exécuter quand même »). Flo doit en être prévenu.
- Les sprites viennent d'une seule image JPG (1344×615) sur fond de papier quadrillé, avec les légendes écrites dessous.

## 4. Approches envisagées

| Approche | Pour | Contre |
|---|---|---|
| **C# .NET 8 + WPF** *(retenue)* | Accès direct aux fonctions de Windows (fenêtres, curseur, plein écran), fenêtres transparentes natives, léger, un seul `.exe` | Windows uniquement (c'est la cible) |
| Electron (web) | Graphisme facile | 200 Mo+ en permanence, interactions avec les fenêtres via des modules natifs fragiles |
| Tauri (Rust + web) | Léger | Les fenêtres web saccadent quand on les déplace en continu |
| Godot (moteur de jeu) | Excellent pour l'animation | Mal fait pour interagir avec les fenêtres des autres applis |

Pour l'affichage, deux options : un calque transparent plein écran, ou une **petite fenêtre qui se déplace** *(retenue)*. Le calque plein écran est coûteux en transparence WPF et bloque les clics de Flo. La petite fenêtre, c'est le modèle Shimeji.

Choisi par Claude, Flo lui ayant délégué la technique. Compilation via GitHub : choix de Flo.

## 5. Ce que Flo voit et fait

### 5.1 Premier lancement
Colvert tombe du haut de l'écran, atterrit, se retourne et dit dans sa bulle : *« Oh… salut ! Moi c'est Colvert, héhéhé. Et toi, tu t'appelles comment ? »*. Une petite case de saisie apparaît sous la bulle. Le surnom est enregistré et utilisé ensuite (« {surnom} »). Le jour du premier lancement devient l'anniversaire de Colvert.

### 5.2 La vie normale
- Colvert marche tranquillement (il est paresseux) sur le **sol** (le haut de la barre des tâches, ou le bas de la zone de travail de chaque écran) et sur le **haut des fenêtres ouvertes**.
- Il est toujours au-dessus des autres fenêtres, mais en temps normal il reste sur ses zones (sol, bords supérieurs). Il n'entre pas dans le contenu de Flo.
- **Gravité** : si la fenêtre sous lui bouge, il est emporté avec elle. Si elle est fermée, réduite ou cachée, il tombe (pose « surpris ») et s'écrase en atterrissant.
- Seule la partie **visible** d'un bord supérieur est une plateforme : la portion recouverte par une fenêtre au-dessus ne compte pas.
- **Plusieurs écrans** : il passe d'un écran à l'autre quand les deux sols se touchent ; sinon il fait demi-tour au bord. La bulle se recale pour toujours rester dans l'écran.
- Il fait des siestes, s'assoit, rêvasse (pose « pensant »), fait des petits saluts.

### 5.3 La souris
- **Il se tourne vers le curseur** quand celui-ci est proche (3/4 ou face).
- **Fonce sur lui** : petit saut, pose « surpris ».
- **Caresse** : survoler Colvert lentement pendant plus de 1,5 s donne la pose « amoureux », Bonheur et Amitié montent.
- **Attraper et lancer** : il pend en pose « surpris », il est lancé avec la vitesse de la souris, puis gravité et atterrissage.
- **Trop de clics** (plus de 5 en 3 s) : il boude. Il est paresseux, donc il prend surtout la pose « triste » ; la vraie colère reste rare.
- **Clic simple** : il dit une petite phrase.

### 5.4 Le menu (clic droit sur Colvert, ou icône près de l'horloge)
- **Nourrir ▸** pomme / cookie / part de gâteau. L'aliment tombe à côté, Colvert y va et le mange (pose « joie »).
- **Jouer** : une balle apparaît. Flo peut l'attraper et la lancer, elle rebondit sur les bords et les plateformes, et Colvert court après.
- **Fiche de Colvert** : ses jauges, ses cœurs d'amitié, son âge, sa personnalité, et plus tard sa collection de cadeaux.
- **Ne pas déranger** (raccourci **Ctrl+Alt+C**) : Colvert disparaît dans un petit nuage et revient au prochain appui.
- **Réglages** et **Quitter**.

### 5.5 Sa présence avec Flo
- Si Flo ne touche à rien depuis plus de 5 min, il s'ennuie, puis s'endort.
- Quand Flo revient (après plus de 10 min d'absence), il le salue (pose « salut ») : *« Ah, te revoilà, {surnom} ! »*.
- **L'heure** : saluts du matin, du midi (il parle de manger), du soir. Après 23 h il bâille, après minuit il dort. Le réveiller la nuit le rend grognon.
- **Les applis** : si la fenêtre au premier plan est Spotify, YouTube, Deezer, VLC ou une autre appli de musique, il danse (rebonds en pose « joie »/« rire », déblocage par niveau). Si Flo tape beaucoup, il prend la pose « pensant », comme s'il lisait par-dessus son épaule.

### 5.6 Le mode pot-de-colle
Quand l'**Amusement** est bas et que Flo est actif, une pression d'attention monte. Trois paliers :

Le cœur du pot-de-colle, ce sont **les bêtises** : il apparaît là où Flo regarde et raconte des âneries dans sa bulle (*« Tu savais que les canards dorment avec un œil ouvert ? Moi j'y arrive pas, héhéhé »*, *« J'ai compté tes fenêtres. Y en a trop. »*). C'est taquin et drôle, jamais nuisible.

1. **Il passe devant** : il traverse l'écran sur le sol, s'arrête au milieu de la fenêtre active, regarde Flo, repart. Bulles : *« Dis… tu fais quoi ? »*.
2. **Il monte** : il grimpe sur la fenêtre active et la traverse lentement par le haut en s'arrêtant au milieu. *« J'ai faiiim… enfin, je m'ennuie… les deux, héhéhé »*.
3. **Il se colle à la vitre** : il flotte au centre de la zone de contenu de la fenêtre active, sans gravité, collé « contre l'écran » (pose face ou « triste »). Il suit un peu le curseur et soupire. Si le mode taquin est activé et le niveau d'amitié suffisant, il **pousse doucement** la fenêtre :
   - seulement si la fenêtre n'est pas maximisée ;
   - jamais pendant une saisie (aucune entrée clavier/souris depuis 2 s) ;
   - au plus 40 px au total ;
   - une fois par 10 min au maximum.

Il n'entre jamais en mode pot-de-colle pendant un plein écran, en mode Ne pas déranger, ou dans les 15 minutes après avoir été occupé.

### 5.7 Occuper ou punir
- **Occuper** = n'importe quel soin : nourrir, jouer, caresser. Le mode pot-de-colle s'arrête, l'Amusement remonte, Bonheur et Amitié montent, et il reste calme au moins 15 minutes. La nourriture compte double (il est paresseux).
- **Punir** = attraper Colvert et le lâcher sur **le coin**, une petite boîte qui apparaît en bas à droite dès qu'on l'attrape en mode pot-de-colle (ou par le menu « Au coin ! »).
  - Il reste dos tourné (pose « dos ») pendant 5 minutes, avec parfois une bulle « … ».
  - Ensuite il boude 20 minutes : pose « triste », réponses courtes.
  - Bonheur −20, Amitié −10.
  - Il gagne aussi de la **Rancune**, une jauge cachée. Chaque punition dans les 24 h en ajoute, et plus elle est haute, plus le pot-de-colle revient vite et vire tôt au palier 3. Elle redescend avec les soins et le temps (−10 par jour).

### 5.8 L'amitié (cœurs)
Les points d'amitié montent avec les soins et le temps passé ensemble, et baissent avec les punitions et l'abandon. Il y a 10 niveaux, à seuils croissants. Déblocages :

| Niveau | Débloque |
|---|---|
| 1 | Marche, sol, siestes, caresses, nourriture, balle |
| 2 | S'asseoir sur les fenêtres |
| 3 | Sauter sur le haut des fenêtres |
| 4 | Cadeaux (petit paquet posé au sol, à ouvrir d'un clic, va dans la collection) |
| 5 | Danse avec les applis de musique |
| 6 | Lettres (une petite fenêtre façon lettre, de temps en temps) |
| 7 | Mode taquin (pousser les fenêtres, si activé dans les réglages) |
| 8–10 | Plus de répliques, cadeaux plus rares ; réservé aux tenues plus tard |

### 5.9 Jamais méchant, jamais mort
Les jauges ne descendent jamais sous 10. Quand l'appli est fermée, le temps compte à 25 %, plafonné à 48 h. Au retour, Colvert dit qu'il s'est ennuyé, sans drame.

## 6. Le système de jauges (valeurs de départ, à ajuster)

Toutes les jauges vont de 0 à 100, **100 = bien**. Dans la fiche, elles s'appellent **Ventre, Énergie, Bonheur, Amusement** (l'ennui de Flo correspond à un Amusement bas).

| Jauge | Évolution par heure, appli ouverte | Remonte avec |
|---|---|---|
| Ventre | −10 (paresseux, il a faim plus vite) | Nourriture : +25 à +40 |
| Énergie | −6 éveillé, +25 endormi | Sommeil |
| Amusement | −12 si Flo est actif et ne s'occupe pas de lui, −3 sinon | Balle +30, caresse +10, clic +3 |
| Bonheur | Tend vers la moyenne des trois autres (10 %/h) | Soins ; −20 punition |

**Humeur affichée**, par ordre de priorité :
1. Puni ou boudeur
2. Endormi
3. Énergie < 20 : somnolent
4. Ventre < 25 : affamé, triste, parle de nourriture
5. Amusement < 30 : pot-de-colle
6. Bonheur > 75 : joyeux
7. Bonheur < 30 : triste
8. Sinon : neutre

## 7. Bulle et voix

**La bulle**
- Petite fenêtre séparée au-dessus de Colvert : fond crème `#FFF8E7`, coins très arrondis, ombre douce, texte brun foncé, police arrondie.
- **Étiquette « Colvert »** en pastille orangée légèrement penchée, en haut à gauche.
- Le texte s'écrit à environ 30 caractères/s. Un clic sur la bulle passe à la fin. Elle reste affichée 2,5 s plus 50 ms par caractère.
- Au plus deux lignes, environ 70 caractères.
- Au plus une bulle spontanée toutes les 3 minutes, sauf en pot-de-colle, en réponse à une action de Flo, ou pour un événement.

**La voix « babillage »**
- Synthétisée dans le code, aucun échantillon externe.
- Chaque lettre devient une syllabe courte (environ 55 ms) : timbre de voyelle par classe de lettre, hauteur qui varie légèrement selon la lettre. Espace : silence court. Ponctuation : pause plus longue. « ? » : la fin monte. « ! » : plus aigu et plus fort.
- Voix de paresseux : plus grave et plus lente que la moyenne.
- Le son est généré en mémoire (WAV) pour toute la phrase, et démarre en même temps que l'écriture des lettres pour qu'ils restent calés.
- Réglages : son activé/coupé, volume.
- Critère d'acceptation : Flo trouve que ça sonne « mignon et babillé », pas comme des bips.

**Les répliques**
- Banque de phrases originales en français, rangées par catégorie : salut matin/midi/soir/nuit, retour, faim, sommeil, ennui palier 1/2/3, caresse, mangé, jeu, puni, bouderie, réveillé, cadeau, lettre, anniversaires, saison hiver/Noël, musique, clic.
- Environ 8 à 12 phrases par catégorie, ton paresseux, « héhéhé » à la fin d'environ 40 % des phrases.
- **Histoires** : des récits de sa vie en plusieurs bulles (déménagement dans l'ordi, la corbeille, tonton Gaston, Bernard l'escargot…). Ils viennent quand il est de bonne humeur et que Flo clique sur lui, ou quand il rêvasse. Une histoire ne revient pas avant plusieurs jours.
- **Pensées bizarres** : des phrases isolées, dites au hasard.
- La source de référence de tous les textes est `docs/dialogues-colvert.md`, à convertir en fichier de données (`dialogues.json`) embarqué dans l'appli.

## 8. Les sprites

Découpage de la planche de Flo en 14 PNG transparents :
- **Vues** : face, profil, dos, 3/4.
- **Émotions** : joie, colère, amoureux, triste, surpris, rire.
- **Actions** : marche, salut, endormi, pensant.

Procédé :
1. Découper chaque case.
2. Retirer les légendes.
3. Retirer le fond crème et le quadrillage en remplissant depuis les bords, avec une tolérance sur la couleur.
4. Garder tous les morceaux du personnage et des emotes (notes, cœurs, Zz, « ! », « ? »).
5. Lisser le contour.
6. Ajouter une fine marge.

**Risque connu** : le pull blanc est proche du fond crème. Il faut vérifier chaque PNG à l'œil, en le posant sur un fond sombre et sur un fond clair. Si le résultat est sale, demander à Flo les originaux sans fond.

**Correspondance des poses**

| Situation | Pose |
|---|---|
| Repos | Face |
| Marche latérale | Profil, retourné en miroir selon la direction ; alterne avec un léger rebond |
| Marche vers Flo | Pose « marche » |
| Au coin | Dos |
| Se tourner vers le curseur | 3/4 |
| Autres | Émotions et actions telles quelles |

Les images vont dans `skins/defaut/`, avec un `skin.json` qui associe une pose à un fichier ou à une liste d'images (pour accepter l'animation image par image plus tard).

**Animation par le code**
- Rebond et légère inclinaison à la marche.
- Respiration au repos.
- Écrasement à l'atterrissage.
- Petit saut de joie.
- Balancement en dansant.
- Respiration lente endormi.
- Retournement horizontal selon la direction.

Taille à l'écran : environ 110 px de haut à 100 % de zoom d'affichage. Réglable : petit, moyen, grand.

## 9. Architecture

Deux projets C# et un projet de tests :

- **`Colvert.Core`** (`net8.0`, sans rien de Windows) : jauges, humeur, amitié, rancune, choix des comportements, pression d'attention, sélection des répliques, synthèse de la voix (vers des octets WAV), modèle et migration de sauvegarde, physique (gravité, plateformes, collisions) sur un modèle du monde abstrait. Tout ce qui se teste vit ici.
- **`Colvert.App`** (`net8.0-windows`, WPF + `UseWindowsForms` pour l'icône près de l'horloge) :
  - fenêtres : Colvert, bulle, balle, nourriture, coin, fiche, réglages, lettre ;
  - accès à Windows ;
  - capteur du monde ;
  - boucle de jeu ;
  - lecture du son ;
  - raccourci clavier global ;
  - lancement au démarrage.
- **`Colvert.Tests`** (xUnit) : tests de `Colvert.Core`.

### Points techniques imposés
- **Mise à l'échelle** : déclarée `PerMonitorV2` dans le manifeste. Le monde est calculé en **pixels physiques**, les fenêtres sont placées avec `SetWindowPos`, et le sprite est mis à l'échelle selon le zoom d'affichage de l'écran où se trouve Colvert.
- **La fenêtre de Colvert** :
  - sans bordure, transparente, toujours au-dessus ;
  - absente de la barre des tâches ;
  - `WS_EX_TOOLWINDOW` : absente d'Alt+Tab ;
  - **`WS_EX_NOACTIVATE`** : ne prend jamais le focus. Seuls les menus et les fenêtres de la fiche ou des réglages s'activent.
- **Capteur des fenêtres** (10 fois par seconde) : `EnumWindows` dans l'ordre d'empilement.
  - Garder les fenêtres visibles, non réduites, non masquées (`DWMWA_CLOAKED`), avec un titre, hors fenêtres d'outils, hors fenêtres de Colvert.
  - Contours via `DWMWA_EXTENDED_FRAME_BOUNDS`.
  - Plateformes = bords supérieurs moins les parties recouvertes par les fenêtres au-dessus, plus le sol de chaque écran (bas de la zone de travail).
- **Plein écran / présentation** : `SHQueryUserNotificationState`, plus un test « la fenêtre au premier plan couvre tout son écran ». Dans ces cas, Colvert se cache et la pression d'attention s'arrête.
- **Présence de Flo** : `GetLastInputInfo`. Curseur : `GetCursorPos`. Appli au premier plan : nom du processus de la fenêtre au premier plan.
- **Boucle de jeu** à 30 images par seconde. Le capteur tourne à un rythme séparé, et les jauges sont mises à jour chaque seconde.
- **Sauvegarde** :
  - fichier `%APPDATA%\Colvert\save.json`, avec un numéro de version du format ;
  - écriture atomique (fichier temporaire, puis remplacement) et une copie `.bak` ;
  - sauvegarde toutes les 60 s et à la fermeture ;
  - si le fichier est illisible, on repart de la `.bak`.
- **Raccourci global** : `RegisterHotKey` (Ctrl+Alt+C par défaut).
- **Lancement au démarrage** : clé `HKCU\…\Run`, activé par défaut, désactivable.
- **Son** : WAV en mémoire joué par `System.Media.SoundPlayer` (aucune dépendance).
- **Style des fenêtres** (fiche, réglages, lettre) : clair, aéré, crème et blanc, coins arrondis, rien de sombre ni de chargé.

## 10. Compilation et livraison
- Le dépôt GitHub de Flo contient le code, ce document et le plan.
- Un workflow GitHub Actions sur `windows-latest` compile, lance les tests, puis publie un `.exe` unique et autonome (`win-x64`, sans .NET à installer) à télécharger. Chaque étape a sa version publiée (Release).
- Un `LISEZMOI.md` explique en français simple : télécharger, dézipper, lancer, et passer l'avertissement SmartScreen.

## 11. Étapes de construction (une livraison testée par Flo à chaque fois)

1. **Il vit**
   - Sprites découpés.
   - Fenêtre de Colvert : marche, gravité, plateformes, sol, plusieurs écrans.
   - Souris : se tourner, surprise, caresse, attraper/lancer, clics.
   - Les 4 jauges et l'humeur.
   - Menu et icône près de l'horloge : nourrir, balle, Ne pas déranger, quitter.
   - Sauvegarde, masquage en plein écran, CI et `.exe`.
2. **Il a du caractère**
   - Pot-de-colle en 3 paliers.
   - Occuper et punir (le coin, la rancune).
   - Amitié et déblocages.
   - Fiche de Colvert.
   - Bulle et voix babillée, premier lancement avec le surnom, répliques de base.
3. **Les petits plus**
   - Saluts selon l'heure et sommeil de nuit.
   - Musique et danse, « lit par-dessus l'épaule ».
   - Cadeaux et collection, lettres, anniversaires, saison.
   - Mode taquin.
   - Réglages complets : taille, son, raccourci, démarrage.

## 12. Laissé au constructeur
- Les formules exactes de la synthèse vocale, à condition de respecter le critère d'acceptation.
- Les valeurs fines des jauges et des seuils d'amitié, dans l'esprit du tableau de la section 6.
- Le choix de la police arrondie (une police libre intégrée, par exemple Nunito, sinon Segoe UI).
- Le dessin des aliments, de la balle, du coin, du paquet cadeau : en vectoriel XAML, dans le style doux du canard.
- L'écriture des répliques, dans le ton décrit.

## 13. Choix faits par Claude (à vérifier par Flo)
- Colvert est toujours au-dessus des fenêtres, mais n'entre dans le contenu qu'en pot-de-colle (palier 3 « collé à la vitre »).
- La colère (pose rouge) est réservée aux clics répétés, au réveil de nuit et au palier 3 ; il est paresseux, donc il boude plutôt qu'il ne s'énerve.
- Punition : 5 min au coin, 20 min de bouderie, Bonheur −20, Amitié −10, plus de la rancune.
- Le mode taquin (pousser doucement les fenêtres) est débloqué au niveau 7 mais **désactivé par défaut** : Flo l'active s'il en a envie.
- Ne pas déranger : Ctrl+Alt+C. Lancement au démarrage activé par défaut.
- Quand l'appli est fermée, le temps compte à 25 %, plafonné à 48 h ; les jauges ne descendent jamais sous 10.

## 14. Additif (14 décembre, après l'étape 2) — fluidité et étape 3

À la demande de Flo (« le perso n'est pas fluide », s'inspirer de l'esprit des emotes de *Wild World*, même direction artistique) :
- Rendu synchronisé à l'écran (`CompositionTarget.Rendering`), au lieu d'une horloge à 30 i/s.
- Chaque pose est découpée au cou en deux calques (corps / tête). `HeadAnimator` anime la tête : retard sur le corps, hochement à chaque syllabe, inclinaison vers le curseur.
- Fondu de 0,12 s et petit « pop » entre deux poses.
- Les emotes figées de la planche sont retirées ; `EmoteAnimator` anime des emotes vectorielles originales.
- Pistes pour des images supplémentaires : `docs/images-a-dessiner.md`.

Étape 3 livrée en une fois (Flo absent, choix de Claude notés au journal) :
- saluts par période ; sommeil de minuit à 7 h ; réveil grognon (état `Grumpy`) ;
- danse sur la musique (niveau 5) ;
- cadeaux (niveau 4, au plus un toutes les 20 h, collection dans la fiche) ;
- lettres (niveau 6, au plus une tous les 3 jours, 8 lettres) ;
- anniversaires, nouvel an, hiver ;
- mode taquin (niveau 7, désactivé par défaut, 20 px par poussée, 40 px au maximum, toutes les 10 min) ;
- réglages ; lancement au démarrage activé par défaut.
