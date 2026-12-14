# Améliorer les animations de Colvert : ce qui est fait, et ce que tu peux dessiner

## Ce que fait déjà l'appli (version 0.3)

- **Rendu fluide** : Colvert est redessiné au rythme de ton écran (60 images/s ou plus) au lieu de 30.
- **Tête et corps séparés** : chaque pose de ta planche est coupée au niveau du cou. La tête bouge toute seule, avec un petit retard sur le corps (c'est ce « mouvement secondaire » qui rend un personnage souple) :
  - elle hoche à chaque syllabe quand il parle ;
  - elle se penche vers ta souris, quand il réfléchit, quand il dort ;
  - elle se balance quand il danse, mâchonne quand il mange.
- **Fondu entre les poses** : un enchaînement doux de 0,12 s avec un petit « pop », au lieu d'un changement d'image brutal.
- **Emotes animées**, dans l'esprit des émotions des habitants : étoiles qui scintillent, notes et cœurs qui s'envolent, « Z » qui montent, veine de colère qui bat, nuage de vapeur, goutte de sueur, spirale de déprime, « ! » qui surgit, « ? » qui oscille, fleurs qui éclosent. Elles sont toutes dessinées par l'appli (dessins originaux). Celles qui étaient figées sur ta planche ont été retirées pour ne pas faire doublon.

## Ce que tu peux dessiner pour aller plus loin (facultatif)

Le moteur accepte déjà plusieurs images par pose. Par ordre d'effet sur la fluidité :

1. **Clignement des yeux** : la tête de face, de 3/4 et de profil avec les **yeux fermés** (3 images). Il clignera de temps en temps : c'est le détail qui rend un personnage le plus vivant. *(Il me faudra une petite modification de code, prévue.)*
2. **Cycle de marche de profil** : 4 à 6 images où seules les **pattes** changent (patte avant, pieds joints, patte arrière…). La tête reste identique, c'est elle que l'appli anime.
3. **Ailes séparées** : chaque aile sur sa propre image, pour qu'il puisse les agiter (salut, joie, panique en tombant).
4. **Bec ouvert / fermé** pour la vue de face : il « parlera » vraiment pendant son babillage.

### Règles pour que tout s'assemble
- **PNG transparent**, sans fond, sans quadrillage, sans texte.
- **Même échelle pour toutes les images** : la vue de face mesure environ 180 px de haut. (Sur ta planche actuelle, les rangées 2 et 3 sont dessinées plus petites et l'appli doit les agrandir, ce qui les rend un peu floues.)
- **Même cadrage** : toutes les images d'une même pose ont exactement la même taille, avec le canard au même endroit (pieds en bas, au centre).
- **Pas d'emotes dessinées** (notes, cœurs…) : l'appli s'en charge.
- Noms de fichiers : `pose_numero.png`, par exemple `marche_1.png`, `marche_2.png`, `face_yeux_fermes.png`.

Envoie-les-moi quand tu veux, je les intègre.
