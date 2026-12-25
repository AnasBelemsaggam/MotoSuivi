using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace MotoSuivi;
public class GestionMoto
{
    public List<Moto> Motos { get; set; } = new();
    public List<Proprietaire> Proprietaires { get; set; } = new();
    public Proprietaire Responsable(Moto m) =>
        Proprietaires.Find(p => p.Id == m.ProprietaireId);
    public IEnumerable<Moto> Rechercher(string texte) =>
        Motos.Where(m => $"{m} {m.Annee} {Responsable(m)}".Contains(
            texte.Trim(), StringComparison.CurrentCultureIgnoreCase));
    public void AjouterOuModifier(Moto fiche, Moto ancienne)
    {
        if (Motos.Any(m => m != ancienne && string.Equals(m.Plaque, fiche.Plaque,
            StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Cette immatriculation existe déjà.");
        if (ancienne == null) Motos.Add(fiche);
        else
        {
            if (ancienne.Historique.Any(e => e.Km > fiche.Compteur))
                throw new ArgumentException("Compteur inférieur à un relevé enregistré.");
            fiche.Historique = ancienne.Historique;
            fiche.Plans = ancienne.Plans;
            Motos[Motos.IndexOf(ancienne)] = fiche;
        }
    }
    public void Supprimer(Moto m) => Motos.Remove(m);
    public void Supprimer(Proprietaire p)
    {
        if (Motos.Any(m => m.ProprietaireId == p.Id))
            throw new ArgumentException("Dissociez les motos de ce propriétaire avant de le supprimer.");
        Proprietaires.Remove(p);
    }
    public static GestionMoto Charger(string chemin)
    {
        if (!File.Exists(chemin)) return new GestionMoto();
        string json = File.ReadAllText(chemin);
        // La première version enregistrait directement une liste de motos.
        if (json.TrimStart().StartsWith("["))
            return new GestionMoto { Motos = JsonSerializer.Deserialize<List<Moto>>(json) };
        return JsonSerializer.Deserialize<GestionMoto>(json) ?? throw new InvalidDataException();
    }
}
