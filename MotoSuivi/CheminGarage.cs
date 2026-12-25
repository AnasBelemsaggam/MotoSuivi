using System;
using System.IO;

namespace MotoSuivi
{
    public static class CheminGarage
    {
        // Depuis Application ou bin/Debug, remonter au dossier commun du projet.
        public static string Depuis(string depart)
        {
            for (var dossier = new DirectoryInfo(depart); dossier != null; dossier = dossier.Parent)
            {
                string racine = dossier.FullName;
                if (File.Exists(Path.Combine(racine, "MotoSuivi", "MotoSuivi.csproj")) ||
                    (Directory.Exists(Path.Combine(racine, "Application")) &&
                     Directory.Exists(Path.Combine(racine, "Database"))))
                    return Path.Combine(racine, "Database", "garage.db");
            }
            throw new DirectoryNotFoundException("Conservez les dossiers Application et Database ensemble dans MotoSuivi.");
        }
    }
}
