# MotoSuivi

Application Windows de gestion et de suivi de l’entretien des motos, réalisée en C# avec WPF et SQLite.

## Lancer le projet

Installez le SDK .NET 11 sous Windows, puis exécutez ces commandes à la racine du dépôt.

```powershell
dotnet restore MotoSuivi/MotoSuivi.csproj
dotnet run --project MotoSuivi/MotoSuivi.csproj
```

Dans VS Code, ouvrez la racine du dépôt avec l’extension C# et appuyez sur F5.

## Première utilisation

Au premier lancement, créez le compte administrateur avec un mot de passe de 10 caractères. Dans Utilisateurs, choisissez « + Propriétaire » pour créer une fiche et son compte. Un utilisateur peut aussi s’inscrire depuis la page de connexion.

Chaque propriétaire voit ses motos et peut mettre à jour ses compteurs. L’administrateur dispose d’une vue sur le garage entier.

## Suivi des entretiens

- Définissez un premier intervalle pour chaque opération.
- Consultez les alertes quand il reste 500 km ou 30 jours avant une échéance.
- Choisissez « Marquer comme fait » pour enregistrer le travail et recalculer le prochain seuil à partir du compteur réel.
- Consultez l’historique et comparez les dépenses en dirhams.

## Données

L’application crée Database/garage.db au premier lancement. Git exclut la base, les photos qu’elle contient et les fichiers de compilation. Pour sauvegarder le garage, fermez MotoSuivi et copiez la base dans un emplacement sûr.

## Équipe

Belemsaggam Anas et Aafif Hajar, groupe 4IIR3, EMSI.
