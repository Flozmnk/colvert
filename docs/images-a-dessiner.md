# Améliorer les animations de Colvert : ce qui est fait, et ce que tu peux dessiner

## Ce que fait déjà l'appli (version 0.3)

- **Rendu fluide** : Colvert est redessiné au rythme de ton écran (60 images/s ou plus) au lieu de 30.
- **Tête et corps séparés** : chaque pose de ta planche est coupée au niveau du cou. La tête bouge toute seule, avec un petit retard sur le corps (c'est ce « mouvement secondaire » qui rend un personnage souple) :
  - elle hoche à chaque syllabe quand il parle ;
  - elle se penche vers ta souris, quand il réfléchit, quand il dort ;
  - elle se balance quand il danse, mâchonne quand il mange.
- **Fondu entre les poses** : un enchaînement doux de 0,12 s avec un petit « pop », au lieu d'un changement d'image brutal.
- **Emotes animées**, dans l'esprit des émotions des habitants : étoiles qui scintillent, notes et cœurs qui s'envolent, « Z » qui montent, veine de colère qui bat, nuage de vapeur, goutte de sueur, spirale de déprime, « ! » qui surgit, « ? » qui oscille, fleurs qui éclosent. Elles sont toutes dessinées par l'appli (dessins originaux). Celles qui étaient figées sur ta planche ont été retirées pour ne pas faire doublon.

## Ajouté ensuite (animations v2), toujours sans nouveaux dessins

- **Clignement des yeux** : l'outil `tools/enrich_sprites.py` efface les yeux ouverts et dessine une paupière (vues de face, 3/4, profil, marche, salut, surpris, réfléchit, assis).
- **Pattes séparées** : elles marchent à tour de rôle, pendouillent quand on le tient, pédalent quand il tombe, tapent en rythme quand il danse, tapent du pied quand il boude.
- **Nouvelle pose « assis, yeux ouverts »** : ta tête de face posée sur le corps assis de « endormi ».
- **Demi-tour animé**, **accroupissement avant un saut** puis étirement, **inclinaison** quand il vole ou qu'on le traîne.

## Ajouté ensuite : tes planches d'animations (16 émotions × 4 directions × 6 images)

`tools/import_clips.py` découpe tes 8 planches (rangées 1-4 et 5-8 = deux émotions, une rangée par direction)
en 384 images, garde les effets dessinés (notes, Zz, larmes, poussière…) et les joue image par image :

| Moment | Animation |
|---|---|
| Caresse | love (yeux en cœur avec lovestruck à partir de 7 cœurs) |
| Surpris par la souris | surprise |
| Attrapé, en chute | shock (il agite les ailes) |
| Réveillé la nuit | angry (il tape du pied) |
| Boude / au coin | sad de face / sad de dos |
| Collé à ta fenêtre | cry |
| S'endort | sleepy_sit (bâille, s'assoupit, Zz) |
| Assis et fatigué / debout et fatigué | sleepy_sit / sleepy (bâillements) |
| Fait coucou | joy (images du salut) |
| Joyeux au repos | sing (il chantonne) ; laugh |
| Réfléchit / s'ennuie | think / puzzled |
| Danse | joy + sing, en changeant de direction |

Les marches, sauts et le reste gardent le pantin animé (corps, tête, pattes).
Encore inutilisées : `happy_tears`, `furious` (idées : réconciliation, trop de clics).

## Ce que tu peux dessiner pour aller plus loin (facultatif)

Le moteur accepte déjà plusieurs images par pose. Par ordre d'effet sur la fluidité :

1. **Yeux fermés dessinés à la main** (face, 3/4, profil) : plus nets que la retouche automatique.
2. **Une planche « marche »** (même format que tes planches d'émotions : 6 images × 4 directions), visage neutre : c'est la seule grosse animation qui manque. En attendant, le pantin marche avec les pattes découpées.
3. **Cycle de marche de profil** : 4 à 6 images où seules les **pattes** changent (patte avant, pieds joints, patte arrière…). La tête reste identique, c'est elle que l'appli anime.
4. **Ailes séparées** : chaque aile sur sa propre image, pour qu'il puisse les agiter (salut, joie, panique en tombant).
5. **Bec ouvert / fermé** pour la vue de face : il « parlera » vraiment pendant son babillage.

### Règles pour que tout s'assemble
- **PNG transparent**, sans fond, sans quadrillage, sans texte.
- **Même échelle pour toutes les images** : la vue de face mesure environ 180 px de haut. (Sur ta planche actuelle, les rangées 2 et 3 sont dessinées plus petites et l'appli doit les agrandir, ce qui les rend un peu floues.)
- **Même cadrage** : toutes les images d'une même pose ont exactement la même taille, avec le canard au même endroit (pieds en bas, au centre).
- **Pas d'emotes dessinées** (notes, cœurs…) : l'appli s'en charge.
- Noms de fichiers : `pose_numero.png`, par exemple `marche_1.png`, `marche_2.png`, `face_yeux_fermes.png`.

Envoie-les-moi quand tu veux, je les intègre.
