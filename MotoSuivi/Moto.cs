using System;
using System.Collections.Generic;
using System.Linq;
namespace MotoSuivi;
public abstract class Personne
{
    public string Nom { get; set; }
    public string Prenom { get; set; }
    public abstract string Identite();
}
public class Proprietaire : Personne
{
    public int Id { get; set; }
    public string Telephone { get; set; }
    public override string Identite() => $"{Prenom} {Nom}";
    public override string ToString() => $"{Identite()} · {Telephone}";
}
public class Entretien
{
    public long Id { get; set; }
    public string Type { get; set; }
    public DateTime Date { get; set; }
    public int Km { get; set; }
    public int Prochain { get; set; }
    public int? IntervalleMois { get; set; }
    public string Categorie { get; set; } = "Entretien courant";
    public string Pieces { get; set; }
    public string Garage { get; set; }
    public string Mecanicien { get; set; }
    public string Notes { get; set; }
    public DateTime? DatePrevue { get; set; }
    public DateTime? Echeance() => DatePrevue ?? ( IntervalleMois.HasValue ? Date.AddMonths(IntervalleMois.Value) : null);
    public string Etat(int compteur)
    {
        int km = Prochain - compteur;
        double jours = (Echeance() - DateTime.Today)?.TotalDays ?? double.MaxValue;
        if (km < 0 || jours < 0) return "En retard";
        if (km == 0 || jours == 0) return "À faire";
        if (km <= 500 || jours <= 30) return "À prévoir";
        return "À jour";
    }
    public decimal Cout { get; set; }
}
public class Moto
{
    public byte[] Photo { get; set; }
    public string Marque { get; set; } = "";
    public string Modele { get; set; }
    public int? Annee { get; set; }
    public string Plaque { get; set; }
    public int Compteur { get; set; }
    public int? ProprietaireId { get; set; }
    public List<Entretien> Plans { get; set; } = new();
    public List<Entretien> Historique { get; set; } = new();
    public override string ToString() => $"{Marque} {Modele} · {Plaque}".Trim();
    // Seule une intervention réalisée donne un intervalle réutilisable.
    public Entretien DernierEffectue(string type) => Historique.Where(e => e.Type == type)
        .OrderByDescending(e => e.Date).ThenByDescending(e => e.Km).FirstOrDefault();

    public Entretien Proposer(string type)
    {
        var precedent = DernierEffectue(type);
        if (precedent == null) return null;
        int intervalle = precedent.Prochain - precedent.Km;
        if (intervalle <= 0 || (long)Compteur + intervalle > int.MaxValue) return null;
        return new Entretien {
            Type = type, Km = Compteur, Date = DateTime.Today,
            Prochain = Compteur + intervalle, IntervalleMois = precedent.IntervalleMois,
            Categorie = precedent.Categorie
        };
    }

    public decimal Total() => Historique.Sum(e => e.Cout);
    public void Enregistrer(Entretien e, Entretien ancien = null)
    {
        if (e.Date > DateTime.Today || e.Km < 0 || e.Prochain <= e.Km || e.Cout < 0)
            throw new ArgumentException("Vérifiez la date, le coût et le seuil qui doit dépasser le relevé.");
        foreach (Entretien autre in Historique)
        {
            if (autre == ancien) continue;
            if ((autre.Date < e.Date && autre.Km > e.Km) ||
                (autre.Date > e.Date && autre.Km < e.Km))
                throw new ArgumentException("Le relevé contredit les dates de l’historique.");
        }
        if (ancien != null) Historique.Remove(ancien);
        if (ancien == null) Plans.RemoveAll(p => p.Type == e.Type);
        Historique.Insert(0, e);
        Compteur = Math.Max(Compteur, e.Km);
    }
    // Une seule échéance par type, même après une correction de date.
    public IEnumerable<Entretien> Derniers()
    {
        return Plans.Concat(Historique.OrderByDescending(e => e.Date).ThenByDescending(e => e.Km))
            .GroupBy(e => e.Type).Select(g => g.First());
    }
}

