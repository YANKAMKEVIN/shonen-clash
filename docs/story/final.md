# Final : le Noyau menacé

Id `final` — arène `noyau` (déformée par les quatre mondes) — univers Original — niveau du héros plafonné à **40**. Implémentation : `Assets/ShonenClash/Core/Story/FinalContent.cs`. Aucune réplique des œuvres n'est reprise.

**Durée visée** : 25 à 30 minutes. **Boss** : Ombre du Noyau (`ombre_noyau`), 2 phases. **Apprentissage** : `noyau_forme_finale` (forme finale en histoire seulement, voir `docs/tech/plan-p1-p4.md`, question ouverte 2). **Humeur de Kevin** : acceptation — il choisit ce qu'il est. Le Noyau n'est ni une arme ni un fardeau : c'est lui.

**Intrigue** : les quatre fissures convergent vers Kevin parce que le Noyau est le dernier éclat d'une étoile brisée. Les champions se tiennent à ses côtés sans combattre à sa place : leurs trois combats sont des épreuves amicales, une par monde. Le Gardien du Noyau revient, apaisé, en dernier mentor. L'Ombre naît du doute de Kevin et se bat avec les gestes appris, à l'envers.

## Séquence (9 nœuds : 4 combats dont le boss, 3 dialogues, 1 récompense, 1 fin)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `final_d1` | Dialogue | L'arène déchirée, les champions et le Gardien |
| 2 | `final_c1` | Combat | Goku (`goku`, Normal) : épreuve du ki |
| 3 | `final_c2` | Combat | Naruto (`naruto`, Difficile, 100 s) : épreuve des clones |
| 4 | `final_c3` | Combat | Ichigo (`ichigo`, Normal) : épreuve de la lame |
| 5 | `final_d2` | Dialogue | Les quatre énergies se mêlent au violet ; l'Ombre se détache |
| 6 | `final_r1` | Récompense | `noyau_forme_finale`, +350 XP |
| 7 | `final_boss` | Boss | Ombre du Noyau (Difficile, dégâts ×0,9, 150 s) |
| 8 | `final_d3` | Dialogue | Dialogue de fin |
| 9 | `final_end` | Fin | Fin de l'histoire V1 (pas de chapitre suivant) |

Difficulté : Normal, Difficile, Normal, puis boss Difficile atténué ; jamais deux Difficiles d'affilée hors boss. Luffy, qui vient d'être le boss de l'arc 4, n'a pas d'épreuve : il parle au dialogue de fin.

## 1. `final_d1` — Le Noyau menacé

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration (G) | Neutre | L'arène du Noyau est déchirée par quatre ciels mêlés. |
| Kevin (G) | Douleur | Le Noyau cogne dans ma poitrine… Il a peur. |
| Le Noyau (D) | Neutre | Les mondes viennent à toi. Je suis leur dernier éclat. |
| Gardien du Noyau (D) | Neutre | Je reviens, Kevin. Cette fois, comme guide. |
| Goku (D) | Joie | On est là ! Mais c'est toi qui porteras ça. |
| Naruto (D) | Détermination | On ne se bat pas à ta place. On t'aide à te trouver. |
| Ichigo (D) | Neutre | Montre ce que tu as appris. Un à un. |
| Kevin (G) | Détermination | D'accord. Mon premier test : Goku. |

## 2-4. `final_c1` à `final_c3` — Les épreuves

- **c1 Goku** : « Goku teste ton ki : téléporte-toi dans son dos. » / « Aura de ki quand il approche, puis riposte. »
- **c2 Naruto** (Difficile, 100 s) : « Naruto multiplie les clones : vise celui qui frappe. » / « Substitue-toi après son assaut, puis frappe. »
- **c3 Ichigo** : « Ichigo teste ta lame : libère-la quand il recule. » / « Garde parfaite sur sa vague, puis coupe. »

## 5. `final_d2` — L'Ombre naît du doute

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration (G) | Neutre | Ki, chakra, esprit et haki se mêlent au violet du Noyau. |
| Le Noyau (D) | Neutre | Tu me reconnais enfin. Je suis toi. |
| Narration (G) | Neutre | Une ombre se détache de Kevin et prend sa forme. |
| Ombre du Noyau (D) | Colère | Tu doutes. Je suis ce doute, et je prends ta place. |
| Kevin (G) | Détermination | Tu es ce que je craignais d'être. Je te regarde en face. |
| Gardien du Noyau (D) | Neutre | Ne la fuis pas. Reconnais-la. |
| Ombre du Noyau (D) | Colère | Alors bats-moi, si tu l'oses. |

## 6. `final_r1` — Forme finale du Noyau

+350 XP, compétence `noyau_forme_finale` (passif et ultime étendu, pas de technique offerte). Texte : « Le Noyau s'éveille pleinement : un passif puissant et un ultime étendu. » La compétence arrive juste avant l'Ombre, avec le niveau 40 presque atteint.

## 7. `final_boss` — Ombre du Noyau

Niveau d'IA **Difficile**, 150 s, une manche, **dégâts de l'adversaire ×0,9**. Conseils phase 1 : « L'Ombre emprunte les quatre mondes : change de rythme. » / « Elle tire vite : esquive de côté et ferme l'écart. »

- **Phase 1** (100 % → 50 %) : copie sombre qui emprunte les styles des quatre mondes ; tirs d'ombre rapides, corps à corps polyvalent.
- **Bandeau de phase 2** : « L'Ombre rejoue tes gestes, à l'envers ! »
- **Phase 2** (50 % → 0) : **Éclipse noire** (technique 2 de l'Ombre, emplacement 1). Le sol noircit pendant **0,8 s** (signe avant-coureur), puis un disque d'ombre s'étend autour d'elle. Réponses : dash à travers l'onde, ou garde parfaite ; l'Ombre est ouverte après. Conseils : « Le sol noircit ? Une éclipse arrive : DASH à travers ! » / « Elle imite tes gestes : reconnais-la, puis frappe. »

On la bat en acceptant de la reconnaître.

## 8. `final_d3` — Dialogue de fin

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration (G) | Neutre | L'ombre se dissout dans la lumière. Elle fait partie de lui. |
| Kevin (G) | Neutre | Tu avais raison de douter. Ça m'a rendu plus fort. |
| Le Noyau (D) | Neutre | Je ne suis ni une arme ni un fardeau. Je suis toi. |
| Gardien du Noyau (D) | Neutre | Garde-le. Choisis où s'ouvrent les fissures. |
| Goku (D) | Joie | Repasse nous voir ! Un vrai combat t'attend. |
| Luffy (D) | Joie | Et sur le pont, il y a toujours une place pour toi ! |
| Kevin (G) | Détermination | Je reviendrai. Mais cette fois, je choisis mon chemin. |

## 9. `final_end` — Fin de l'histoire V1

Titre : « Fin de l'histoire V1 ». Épilogue : « Les fissures se taisent. Le Noyau bat, calme, en lui. Kevin lève les yeux : un ciel étoilé, enfin complet. » Dernière image : le ciel étoilé complet. Pas de chapitre suivant (`NextChapterId` vide) : `StorySession.CompleteChapter` marque l'histoire terminée.
