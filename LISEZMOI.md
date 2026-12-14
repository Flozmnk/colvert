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
- **Le caresser** : passe lentement la souris sur lui pendant une seconde et demie.
- **Clic droit sur lui** (ou sur l'icône près de l'horloge) :
  - **Nourrir** : pomme, cookie ou part de gâteau. L'aliment tombe et il va le manger.
  - **Jouer à la balle** : il court après. Tu peux attraper la balle et la lancer. Clic droit sur la balle pour la ranger.
  - **Ne pas déranger** : il disparaît. Raccourci : **Ctrl+Alt+C**.
  - **Quitter**.

Il se cache tout seul pendant un jeu, une vidéo en plein écran ou une présentation.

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
