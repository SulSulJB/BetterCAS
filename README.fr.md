# Better CAS

Un mod pour **Les Sims 3** qui rend le Créer un Sim plus rapide et plus facile à utiliser.

*[Read in English](README.md)*

Version actuelle : **2.2** (25 décembre 2026). La version 2.2.1 est en test. Les changements : [CHANGELOG.md](CHANGELOG.md#en-français).

Better CAS est un mod de fan. Il n'est ni affilié à Electronic Arts ou Maxis, ni approuvé par eux.

## Ce qu'il fait

**Catalogues**
- Vêtements, coiffures, maquillage et visages en pages, avec la molette pour les tourner. Seule la page à l'écran est construite.
- Tu choisis combien d'articles par rangée et combien de rangées.
- Mode compact : une vignette par vêtement, et une petite boîte avec ses couleurs.
- Contenu personnalisé en premier, et vêtements de tous les âges (ado à aîné).
- Tous les vêtements dans chaque catégorie de tenue (désactivé par défaut).

**Tenues**
- Jusqu'à cinq tenues par catégorie.
- Une coiffure, une couleur de cheveux et un maquillage propres à chaque tenue.
- Plusieurs accessoires et plusieurs maquillages du même type ensemble.
- Copie des accessoires, de la coiffure ou du maquillage vers d'autres tenues.
- Les tenues de travail et de maternité se modifient.

**Favoris et articles masqués**
- Un cœur sur chaque image pour les favoris, avec dossiers et recherche.
- Clic droit pour cacher un article. Masquage par pack. Une fenêtre pour les faire revenir.

**Sims**
- Babyborn : les bébés dans le Créer un Sim.
- Sirène, Extraterrestre et Plantasim dans les types surnaturels.
- Pronoms, attirance et grossesse : des choix qui comptent dans le jeu.
- « Modifier le Sim », « Modifier la famille » et « Identité du Sim » sur les Sims du monde.

**Curseurs du visage**
- Tous les curseurs marchent, même après la limite de 25 par panneau du jeu.
- On peut les chercher, les classer et les renommer. Clic droit sur un curseur pour le faire aller plus loin.

**Caméra et Créer un style**
- Une caméra plus proche, un zoom plus fin, et le bouton droit de la souris pour déplacer la vue.
- Pose la souris sur un motif pour le voir sur le Sim.

Un guide dans le jeu explique tout : le bouton rond Better CAS, en bas à droite du Créer un Sim. Le mod est traduit dans toutes les langues du jeu.

## Installer

Il faut **MonoPatcher de LazyDuchess**. Better CAS ne se charge pas sans lui.

1. Installe MonoPatcher en suivant ses instructions.
2. Mets `BetterCAS.package` dans `Documents\Electronic Arts\Les Sims 3\Mods\Overrides`. Supprime toute ancienne copie.
3. Supprime les fichiers de cache du jeu : `CASPartCache.package`, `compositorCache.package`, `scriptCache.package` et `simCompositorCache.package`.

Le mod est fait pour les versions 1.67 et 1.69 du jeu. Il marche avec le jeu de base seul ; certains choix demandent leur extension.

## Les autres mods

| Mod | Avec Better CAS |
|---|---|
| Thèmes d'interface (Cloud UI et autres) | Marche. Better CAS prend les couleurs de ton thème. Aucun patch à installer. |
| Tiny UI Fix (just-harry) | Marche. Relance son script après chaque mise à jour de Better CAS. |
| NRaas MasterController | Marche depuis la 2.2. Sa liste noire ne s'applique pas aux listes de Better CAS. |
| Ts3Fixes | Marche. |
| XCAS de CmarNYC **ou** NRaas Expanded Tattoo | Chacun marche. N'utilise pas les deux : ils ajoutent les mêmes endroits à tatouer. |
| Package Smooth Patch (LazyDuchess) | Conflit. Utilise plutôt le Smooth Patch de S3SS. |
| More Columns (Arro) | Conflit. |
| Store Button | Conflit. |

## Signaler un bug

Essaie d'abord le jeu avec seulement Better CAS et MonoPatcher. Si le bug disparaît, c'est un conflit avec un autre mod.

Ouvre ensuite un signalement (« issue ») avec :

1. Ce que tu as fait et ce qui s'est passé.
2. La version de ton jeu.
3. Le fichier `BetterCAS_Errors` de `Documents\Electronic Arts\Les Sims 3`, s'il existe.
4. Une capture d'écran, si ça se voit.

Ces fichiers peuvent contenir les noms de tes Sims et de tes dossiers : lis-les avant de les publier.

## Le compiler soi-même

Tout le contenu du package est dans ce dépôt. Voir [CONTRIBUTING.md](CONTRIBUTING.md) (en anglais).

## Permissions

Le code est public, mais demande d'abord : aucune version modifiée ne peut être partagée, et rien ne peut être repris dans un autre mod, sans l'accord de SulSulJB (par courriel ou sur Discord). Voir [LICENSE.md](LICENSE.md).

## Crédits

- Better CAS est fait par SulSulJB (Jojobou).
- Les pastilles de couleurs viennent du mod CAS Swatches, fait par DuskCat24 et inclus avec son accord.
- MonoPatcher est fait par LazyDuchess. Il est obligatoire et n'est pas inclus.
- Merci aux joueuses et joueurs qui testent le mod et signalent les bugs.

Ce mod est fait avec l'aide d'une IA : SulSulJB le conçoit, le dirige et le teste en jeu. Une partie du code, des interfaces et des outils a été écrite avec Claude, un assistant IA d'Anthropic.
