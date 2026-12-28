# Rescue Services 0.2.2 — audit état du patient/secouriste et facturation, Meitou 0.27.0

Candidat isolé de 0.2.1. Deux gardes Dormant dans le seul fichier de production RescueMod.cs. Aucun changement de tarif, matériel, soin, rayon, recherche d'alliés, temporisation, sauvegarde ou autre fonctionnalité. Aucun jeu graphique, GPU, utilisateur, installation ou publication.

## Trois défauts réellement reproduits
Fixture : vrais objets CharacterHot/CharacterCold et FirstAidSystem du moteur géré local 0.27.0 ; personnages fictifs et une seule phase série de demande, sans tick qui réveillerait les acteurs avant le contrôle.

| Cas | 0.2.1 | 0.2.2 |
|---|---|---|
| Secouriste proche inactif Dormant, seul disponible | Débit de 25 Cats, une tâche native en queue, TreatTarget patient | Aucun débit, aucun ordre ni TreatTarget |
| Ancien TreatTarget chez un secouriste distant Dormant, secouriste local réellement actif | Le lointain inactif bloque la demande, le local n'intervient pas | Le local peut accepter l'intervention, une seule facturation de 25 Cats ; aucune écriture de l'ordre distant |
| Patient Dormant et demande arrivée tardivement | Débit 25 Cats et queue de soin malgré l'inactivité | Refus, aucun débit ni ordre |

Le champ Dormant est un état natif de simulation, pas une preuve de distance réelle, heure de réveil ou disponibilité future. Ce correctif n'interrompt pas d'ancien ordre de soin : il cesse seulement de considérer les personnages dormants comme des participants actifs à un appel. Dès que le patient ou le secouriste revient actif, une nouvelle demande valable passe normalement et ne coûte qu'un seul forfait. Un traitement déjà actif chez un autre personnage reste un motif de refus de doublon.

## Vérification et limites
- Avant : 20 tests natifs d'origine réussis, 5/8 additions réussies, trois échecs ci-dessus.
- Après : **20/20 d'origine + 10/10 additions, EN et FR = 60/60 assertions natives**. Reprise active patient et secouriste, ancien traitement actif, montant négatif/périmé, patient détenu, double commande série, arrêt d'une intervention puis cooldown expirant exactement après 0,25 h restent valides. Une intervention native avec véritable déplacement de NPC et application de bandage sur terrain synthétique est toujours incluse dans les 20 tests d'origine.
- 8/8 tests purs de tarifs : 25 Cats par défaut, réglage 0 à 500, devis gratuit, solde exact, montant insuffisant et négatif refusé. Builds production/tests propres, zéro avertissement/erreur.
- Le cooldown reste celui de la session (non persisté comme documenté). Le registre contient des identifiants de patients pour lesquels un appel a été accepté et purge les délais expirés lors d'une demande. Aucune croissance non bornée démontrée dans ce scénario, aucune modification de gestion mémoire. Pas de test réouverture de vraie sauvegarde ni modification du format de sauvegarde.
- Terrain réel/obstacles, transition de streaming réelle, interface graphique et fonctionnement dans une partie normale restent non validés. La fixture agit sur un état Dormant synthétique réel du moteur géré, sans prétendre reproduire la fréquence de cet état dans une partie. Le coût reste un forfait de déplacement accepté, pas une garantie de soin réussi.

Preuves locales : Build/native-baseline-extra.txt et native-baseline-full.txt, Build/native-after-en_GB.txt et native-after-fr_FR.txt, Build/pure-final.txt. Version 0.2.1 intacte, FCS vide/locale originaux byte-identiques ; aucun autre module modifié.

