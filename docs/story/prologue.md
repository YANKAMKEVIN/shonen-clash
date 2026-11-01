# Prologue : l'éveil du Noyau

Id `prologue` — arène `noyau` — univers Original — niveau du héros plafonné à **5**. Implémentation : `Assets/ShonenClash/Core/Story/PrologueContent.cs`. Voir `bible.md` pour le ton.

**Durée visée** : 8 à 12 minutes. **Boss** : Gardien du Noyau (`gardien_noyau`), 2 phases.

## Choix de conception (échauffement)

Deux échos affaiblis avant le boss :

- `prologue_c1` : **double du héros** (`kevin`, nom « Écho de Kevin »). Il copie les gestes du joueur : parfait pour pratiquer garde puis riposte juste après le tutoriel. PV adverses ×0,6, dégâts ×0,7.
- `prologue_c2` : **fragment du Gardien** (`gardien_noyau`, nom « Écho du Gardien »). Il annonce le boss (lent mais lourd). PV adverses ×0,5, dégâts ×0,6.

Les deux se jouent en 60 s, PV du héros plafonnés à 1000 (la leçon reste serrée), niveau d'IA Facile.

## Séquence

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `prologue_d1` | Dialogue | Éveil : Kevin et la voix du Noyau |
| 2 | `prologue_t1` | Tutoriel | 5 étapes guidées |
| 3 | `prologue_c1` | Combat | Écho de Kevin (Facile) |
| 4 | `prologue_c2` | Combat | Écho du Gardien (Facile) |
| 5 | `prologue_d2` | Dialogue | Le Gardien se dresse |
| 6 | `prologue_boss` | Boss | Gardien du Noyau (Normal, 2 phases) |
| 7 | `prologue_r1` | Récompense | `noyau_tir` confirmé, +150 XP |
| 8 | `prologue_end` | Fin | Vers `arc1_dragonball` |

## 1. `prologue_d1` — Éveil

*Arène vide, brume violette. Kevin se relève, une lueur pulse dans sa poitrine.*

| Locuteur | Émotion | Réplique |
|---|---|---|
| Kevin (G) | Douleur | Ça brûle… Où suis-je ? |
| Le Noyau (D) | Neutre | Tu es en moi. Ou bien je suis en toi. |
| Kevin (G) | Surprise | Cette lueur violette… elle sort de ma poitrine ? |
| Le Noyau (D) | Neutre | Tu m'as avalé enfant. Je me réveille enfin. |
| Kevin (G) | Détermination | Alors dis-moi ce que je dois faire. |
| Le Noyau (D) | Neutre | Bouge. Garde. Frappe. Le reste viendra. |

## 2. `prologue_t1` — « Premiers pas » (tutoriel)

Contre un mannequin d'entraînement sans barre de vie. Chaque étape affiche l'instruction, puis un retour à la réussite.

| Étape | Instruction | Condition | Retour |
|---|---|---|---|
| 1 | Pousse le stick pour te déplacer. | `MoveFor(3 s)` | Bien. Tes jambes t'obéissent. |
| 2 | Maintiens GARDE et bloque 2 coups du mannequin. | `GuardHits(2)` (le mannequin attaque) | Encaissé. Tu tiens debout. |
| 3 | Appuie 3 fois sur DASH pour te propulser. | `DashTimes(3)` | Vif ! Le Noyau t'accompagne. |
| 4 | Tape ATK en rythme : réussis un combo de 3 coups. | `LandCombo(3)` | Trois coups, un seul souffle. |
| 5 | Appuie sur T1 pour lancer le Tir de Noyau. | `UseTechnique("noyau_tir")` | Ta première étincelle. Garde-la. |

Note d'intégration : `noyau_tir` est déjà équipé en T1 au départ (plan 3, « T1 de départ ») ; la récompense du prologue le *confirme*.

## 3. `prologue_c1` — Écho de Kevin

Facile, 60 s, PV du héros ≤ 1000. Conseils affichés :
- Ton écho copie tes gestes : garde, puis riposte.
- Un dash pour éviter ses coups, un combo pour punir.

## 4. `prologue_c2` — Écho du Gardien

Facile, 60 s, PV du héros ≤ 1000. Conseils :
- Il frappe lentement mais fort : garde ou esquive.
- Place un Tir de Noyau (T1) quand il recule.

## 5. `prologue_d2` — Le Gardien se dresse

| Locuteur | Émotion | Réplique |
|---|---|---|
| Gardien du Noyau (D) | Colère | Halte. Le Noyau n'appartient pas à un enfant. |
| Kevin (G) | Colère | Il est dans ma poitrine. Je ne l'ai pas volé ! |
| Gardien du Noyau (D) | Détermination | Alors prouve que tu peux le porter. |
| Le Noyau (D) | Neutre | Il garde la porte des fissures. Passe-le. |
| Kevin (G) | Détermination | Compris. On y va, Noyau. |

## 6. `prologue_boss` — Gardien du Noyau

Niveau d'IA **Normal**, 120 s, une manche, PV du héros non plafonnés.

- **Phase 1** (100 % → 50 % des PV) : combos lents et lourds, garde puis contre-attaque, Tir de Noyau à distance. Conseils : « Ses combos sont lents : garde, puis contre-attaque. » / « Un Tir de Noyau (T1) à distance fait toujours mouche. »
- **Bandeau de phase 2** : « Le Gardien libère le Noyau ! »
- **Phase 2** (50 % → 0) : **Onde du Noyau**. Le sol s'illumine pendant 0,7 s (signe avant-coureur), puis un anneau violet grossit autour du Gardien. Réponse attendue : dash à travers l'anneau, ou garde parfaite. Après l'onde, le Gardien est ouvert. Conseils : « Le sol s'illumine ? Une onde arrive : DASH ! » / « Après l'onde, il est ouvert : fonce et combo. »

## 7. `prologue_r1` — Tir de Noyau confirmé

+150 XP, compétence `noyau_tir`, technique offerte `noyau_tir`. Texte : « Le Noyau fixe en toi son premier geste : l'étincelle devient une technique. »

## 8. `prologue_end` — Prologue terminé

Épilogue (narration) : « Le Gardien s'efface en poussière d'étoile. Derrière lui, une fissure s'ouvre sur un ciel doré, vibrant de ki. » Chapitre suivant : `arc1_dragonball`.
