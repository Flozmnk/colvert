# Colvert 🦆

Un petit canard paresseux qui vit sur ton bureau Windows.

## Installer et lancer

1. Va sur la page **Releases** du dépôt (colonne de droite sur GitHub) et télécharge `Colvert.exe`.
2. Range-le où tu veux (par exemple dans `Documents\Colvert`).
3. Double-clique dessus.
4. Au premier lancement, Windows peut afficher **« Windows a protégé votre ordinateur »**. C'est normal : l'appli n'est pas signée.
   Clique sur **« Informations complémentaires »**, puis **« Exécuter quand même »**.

Colvert tombe du haut de l'écran. Une petite icône de canard apparaît près de l'horloge.

## Ce qu'on peut faire

- **L'attraper** : clique sur lui et déplace la souris, puis lâche-le. Tu peux le lancer !
- **Le caresser** : passe simplement la souris sur lui, sans cliquer (trop de clics l'agacent !).
- **Le chatouiller** : fais des allers-retours rapides avec la souris sur lui.
- **Clic droit sur lui** (ou sur l'icône près de l'horloge) :
  - **Nourrir** : pomme, cookie ou part de gâteau. La friandise est **dans ta main** : tiens-la au-dessus de lui,
    il vient dessous et saute pour l'attraper. Trop haut, il râle. Clic = la lâcher, clic droit = la reprendre.
  - **Jouer ▸ Balle (va chercher !)** : la balle est dans ta main ; lance-la (clic, ou glisser-lâcher).
    Il va la chercher et te la rapporte. Au bout de quelques lancers il est fatigué et s'arrête ; il rejoue après une pause.
    Clic droit sur la balle pour la ranger.
  - **Jouer ▸ Cache-cache** : il part se cacher. On ne voit qu'un bout de lui (au bord de l'écran, ou la tête
    qui dépasse en bas). Clique sur lui pour le trouver ! Il donne des indices.
  - **Fiche de Colvert** : ses jauges et vos cœurs d'amitié (aussi en double-cliquant sur l'icône près de l'horloge).
  - **Au coin !** : pour le punir quand il exagère (il boudera ensuite…).
  - **Voix de Colvert** : coupe ou remet son babillage.
  - **Réglages…** : ton surnom, ton anniversaire, la taille de Colvert, le volume, le mode taquin, le lancement avec Windows.
  - **Ne pas déranger** : il disparaît. Raccourci : **Ctrl+Alt+C**.
  - **Quitter**.

Il se cache tout seul pendant un jeu, une vidéo en plein écran ou une présentation.

**Devant ou derrière les fenêtres** : la plupart du temps, Colvert vit *derrière* tes fenêtres (sur le bureau, ou
juste au-dessus de la fenêtre sur laquelle il est assis). C'est lui qui décide de passer devant : quand il veut
de l'attention, quand vous jouez, ou de temps en temps par curiosité.

## Où sont ses affaires

- Sauvegarde : `%APPDATA%\Colvert\save.json` (et une copie de secours `save.json.bak`).
- En cas de souci : `%APPDATA%\Colvert\erreurs.log`. Envoie ce fichier à Claude pour qu'il corrige.

(Pour ouvrir `%APPDATA%`, tape-le dans la barre d'adresse de l'explorateur de fichiers.)

## Checklist de test — étape 1 « Il vit »

- [ ] Il tombe du haut de l'écran et atterrit sur la barre des tâches (ou sur une fenêtre).
- [ ] Il marche **lentement**, s'arrête, s'assoit, regarde autour de lui.
- [ ] Il se tient debout sur le haut d'une fenêtre (lâche-le dessus).
- [ ] Si tu déplaces cette fenêtre, il est emporté avec elle.
- [ ] Si tu fermes ou réduis cette fenêtre, il tombe.
- [ ] Tu peux l'attraper et le lancer ; il rebondit sur les bords de l'écran.
- [ ] Survol lent = il fait les yeux doux (cœurs).
- [ ] Curseur qui fonce sur lui = il sursaute.
- [ ] Plus de 5 clics rapides = il boude.
- [ ] Nourrir : l'aliment tombe, il y va, il mange.
- [ ] La balle : il court après et la renvoie.
- [ ] Ctrl+Alt+C le fait disparaître puis revenir.
- [ ] Une vidéo YouTube en plein écran le fait disparaître.
- [ ] **Pendant tout ça, tu peux taper au clavier sans qu'il te vole jamais le curseur de saisie.**
- [ ] Quitte puis relance : il se souvient de ses jauges.

## Checklist de test — étape 2 « Il a du caractère »

Pour repartir de zéro (voir le premier lancement) : quitte Colvert et supprime le dossier `%APPDATA%\Colvert`.

- [ ] Premier lancement : il se présente dans sa bulle, en babillant, puis demande ton surnom.
- [ ] Il utilise ton surnom ensuite.
- [ ] La bulle crème avec l'étiquette « Colvert » suit sa tête ; le texte s'écrit au rythme de la voix.
- [ ] Clic sur la bulle : le texte se termine ; second clic : elle se ferme.
- [ ] **Une bulle ne te vole jamais le clavier pendant que tu tapes.**
- [ ] Clic sur lui : une petite phrase, parfois une pensée bizarre, parfois (s'il est joyeux) une histoire en plusieurs bulles.
- [ ] Le nourrir, le caresser, jouer : il réagit en parlant.
- [ ] Fiche de Colvert : jauges, cœurs, « Amis depuis le… ».
- [ ] Pot-de-colle (il faut qu'il s'ennuie : ne t'occupe pas de lui pendant un bon moment en travaillant) :
  - [ ] palier 1 : il vient sous ta fenêtre, te fait coucou et dit une bêtise ;
  - [ ] palier 2 (à partir de 3 cœurs) : il saute sur ta fenêtre ;
  - [ ] palier 3 : il se colle au milieu de ta fenêtre et suit un peu ta souris.
- [ ] Le nourrir ou jouer avec lui l'arrête net.
- [ ] L'attraper pendant qu'il t'embête fait apparaître le coin en bas à droite ; le lâcher dedans le punit (dos tourné, « … »).
- [ ] Après le coin, il boude ; un câlin ou un cookie et il pardonne.
- [ ] « Voix de Colvert » dans le menu coupe le son.

## Mode test

Certaines choses demandent des jours d'amitié (cadeaux, danse, lettres, mode taquin) ou un long ennui (pot-de-colle).
Pour tout essayer tout de suite : **maintiens la touche Maj (⇧) enfoncée et fais un clic droit** sur Colvert
ou sur son icône. Un menu **Mode test** apparaît : cœurs d'amitié, paliers du pot-de-colle, histoire, cadeau,
lettre, danse, anniversaire, sommeil, chute de haut, escalade, cache-cache.

## Checklist de test — les jeux

- [ ] Survol de la souris sans cliquer : il se laisse caresser (cœurs) rapidement.
- [ ] Allers-retours rapides sur lui : il rit aux larmes (chatouilles).
- [ ] Nourrir : la friandise suit ta souris ; tenue au-dessus de lui, il saute et l'attrape ; trop haut, il râle.
- [ ] Balle : lance-la, il la rapporte vers ta souris ; après 5 lancers (ou un peu plus d'une minute) il dit stop et s'assoit.
- [ ] Cache-cache : il disparaît, réapparaît caché au bord de l'écran ; clic = trouvé ; indices toutes les 20 s.
- [ ] Lâche-le de haut (ou Mode test ▸ Chute de haut) : il s'écrase, voit des étoiles, se frotte la tête, puis repart.
- [ ] De temps en temps (ou Mode test ▸ Grimper) : il grimpe le long d'une fenêtre, s'installe en haut et regarde la vue.
- [ ] Ouvre une fenêtre par-dessus lui : il reste derrière. Quand il veut de l'attention, il passe devant.

## Checklist de test — étape 3 « La vie » et animations

- [ ] Il bouge de façon nettement plus fluide ; sa tête bouge un peu toute seule (elle suit ta souris, hoche quand il parle).
- [ ] Les changements de pose se font en douceur.
- [ ] Des emotes animées apparaissent : étoiles (joyeux), cœurs (caresse), Z (sommeil), « ! » (surpris), « ? » (il réfléchit), nuage gris et goutte (il boude).
- [ ] Il te dit bonjour selon le moment de la journée (matin, midi, après-midi, soir).
- [ ] Après minuit il dort ; si tu le réveilles, il est grognon (visage rouge) puis se rendort.
- [ ] À partir de 5 cœurs : il danse quand tu écoutes de la musique (Spotify, YouTube…).
- [ ] À partir de 4 cœurs : de temps en temps il pose un petit paquet cadeau ; clique dessus pour l'ouvrir. Les trésors apparaissent dans sa fiche.
- [ ] À partir de 6 cœurs : il t'écrit parfois une lettre (clic pour la ranger).
- [ ] Réglages : ton anniversaire (il le fête), la taille (petit / moyen / grand), le volume.
- [ ] Mode taquin (désactivé par défaut, 7 cœurs) : quand il est collé à ta fenêtre, il la pousse un peu.
- [ ] Colvert se lance tout seul à l'ouverture de Windows (désactivable dans les réglages).
