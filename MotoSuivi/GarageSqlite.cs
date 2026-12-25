using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
namespace MotoSuivi;
public interface IStockage
{
    GestionMoto Charger(Session session);
    void AjouterMoto(Session session, Moto moto);
    void Planifier(Session session, Moto moto, Entretien plan);
    void Relever(Session session, string plaque, int km);
    void Sauver(GestionMoto garage, Session session, Moto moto = null);
}
public class ConflitGarageException : Exception
{
    public ConflitGarageException() : base("Une autre fenêtre a modifié le garage. Rechargez les données.") {}
}
public sealed partial class GarageSqlite : IStockage
{
    readonly string chemin;
    int version;
    public GarageSqlite(string fichier) => chemin = fichier;
    SqliteConnection Connexion()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
        var options = new SqliteConnectionStringBuilder { DataSource = chemin, ForeignKeys = true };
        var db = new SqliteConnection(options.ToString());
        db.Open();
        return db;
    }
    static int Version(SqliteCommand cmd)
    {
        cmd.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
    public GestionMoto Charger(Session session)
    {
        using var db = Connexion();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        if (session == null) throw new UnauthorizedAccessException();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Plans(Plaque TEXT REFERENCES Motos(Plaque) ON DELETE CASCADE,
                Operation TEXT, Releve INTEGER, Cible INTEGER, Jour TEXT, PRIMARY KEY(Plaque,Operation))
            """;
        cmd.ExecuteNonQuery();
        VerifierSession(cmd,session);
        version = Version(cmd);
        if (version == 0)
        {
            // La création et l’import forment une transaction indivisible.
            var ancien = GestionMoto.Charger(Path.ChangeExtension(chemin, "json"));
            cmd.CommandText = """
                CREATE TABLE Proprietaires(Id INTEGER PRIMARY KEY, Nom TEXT, Prenom TEXT, Telephone TEXT);
                CREATE TABLE Motos(Plaque TEXT PRIMARY KEY, Marque TEXT, Modele TEXT, Annee INTEGER,
                    Compteur INTEGER, ProprietaireId INTEGER REFERENCES Proprietaires(Id), Photo BLOB);
                CREATE TABLE Entretiens(Id INTEGER PRIMARY KEY, Plaque TEXT REFERENCES Motos(Plaque),
                    Operation TEXT, Jour TEXT, Km INTEGER, Prochain INTEGER, Cout TEXT, Mois INTEGER,
                    Categorie TEXT, Pieces TEXT, Garage TEXT, Mecanicien TEXT, Notes TEXT);
                """;
            cmd.ExecuteNonQuery();
            Ecrire(cmd, ancien);
            transaction.Commit();
            version = 1;
            if (!session.Admin) return new GestionMoto();
            return ancien;
        }
        var garage = new GestionMoto();
        var index = new Dictionary<string,Moto>();
        // L'identité vient de la connexion. Un compte sans affectation ne voit aucune ligne.
        cmd.Parameters.AddWithValue("$login",session.Identifiant);
        const string lien = "(SELECT ProprietaireId FROM Comptes WHERE Identifiant=$login AND Administrateur=0)";
        string filtre = session.Admin ? "" : " WHERE ProprietaireId=" + lien;
        cmd.CommandText = "SELECT Id, Nom, Prenom, Telephone FROM Proprietaires" +
            (session.Admin ? "" : " WHERE Id=" + lien);
        using (var r = cmd.ExecuteReader())
            while (r.Read()) garage.Proprietaires.Add(new Proprietaire {
                Id = r.GetInt32(0), Nom = r.GetString(1), Prenom = r.GetString(2), Telephone = r.GetString(3)
            });
        cmd.CommandText = "SELECT Plaque,Marque,Modele,Annee,Compteur,ProprietaireId,Photo FROM Motos" + filtre + " ORDER BY rowid";
        using (var r = cmd.ExecuteReader())
            while (r.Read())
            {
                var m = new Moto {
                    Plaque = r.GetString(0), Marque = r.GetString(1), Modele = r.GetString(2),
                    Annee = r.IsDBNull(3) ? null : r.GetInt32(3), Compteur = r.GetInt32(4),
                    ProprietaireId = r.IsDBNull(5) ? null : r.GetInt32(5), Photo = r[6] as byte[]
                };
                index.Add(m.Plaque, m);
                garage.Motos.Add(m);
            }
        cmd.CommandText = "SELECT Plaque,Operation,Jour,Km,Prochain,Cout,Mois,Categorie,Pieces,Garage,Mecanicien,Notes,Id FROM Entretiens" +
            (session.Admin ? "" : " WHERE Plaque IN (SELECT Plaque FROM Motos" + filtre + ")") + " ORDER BY Jour DESC, Km DESC, Id DESC";
        using (var r = cmd.ExecuteReader())
            while (r.Read()) index[r.GetString(0)].Historique.Add(new Entretien {
                Id = r.GetInt64(12), Type = r.GetString(1), Date = DateTime.ParseExact(r.GetString(2),"O",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind),
                Km = r.GetInt32(3), Prochain = r.GetInt32(4), Cout = decimal.Parse(r.GetString(5), CultureInfo.InvariantCulture),
                IntervalleMois = r.IsDBNull(6) ? null : r.GetInt32(6), Categorie = r[7] as string,
                Pieces = r[8] as string, Garage = r[9] as string, Mecanicien = r[10] as string, Notes = r[11] as string
            });
        cmd.CommandText = "SELECT Plaque,Operation,Releve,Cible,Jour FROM Plans" +
            (session.Admin ? "" : " WHERE Plaque IN (SELECT Plaque FROM Motos" + filtre + ")");
        using (var r = cmd.ExecuteReader())
            while (r.Read()) index[r.GetString(0)].Plans.Add(new Entretien {
                Type = r.GetString(1), Km = r.GetInt32(2), Prochain = r.GetInt32(3),
                DatePrevue = r.IsDBNull(4) ? null : DateTime.ParseExact(r.GetString(4),"yyyy-MM-dd",CultureInfo.InvariantCulture)
            });
        transaction.Commit();
        return garage;
    }
    void ExecuterAjout(Session session, string sql, params object[] valeurs)
    {
        using var db = Connexion();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        VerifierSession(cmd,session);
        if (Version(cmd) != version) throw new ConflitGarageException();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("$login", session.Identifiant);
        for (int i=0; i<valeurs.Length; i++)
            cmd.Parameters.AddWithValue("$p"+i,valeurs[i] ?? DBNull.Value);
        if (cmd.ExecuteNonQuery()!=1)
            throw new ArgumentException("Vérifiez l’immatriculation et le propriétaire de la moto.");
        cmd.CommandText = "PRAGMA user_version="+(version+1);
        cmd.ExecuteNonQuery();
        transaction.Commit();
        version++;
    }

    public void AjouterMoto(Session session, Moto moto)
    {
        // Le compte connecté détermine le propriétaire, même si la fiche est modifiée.
        ExecuterAjout(session, """
            INSERT OR IGNORE INTO Motos(Plaque,Marque,Modele,Annee,Compteur,ProprietaireId,Photo)
            SELECT $p0,$p1,$p2,$p3,$p4,ProprietaireId,$p5 FROM Comptes
            WHERE Identifiant=$login AND Administrateur=0 AND ProprietaireId IS NOT NULL
            AND NOT EXISTS(SELECT 1 FROM Motos WHERE Plaque=$p0 COLLATE NOCASE)
            """, moto.Plaque,moto.Marque,moto.Modele,moto.Annee,moto.Compteur,moto.Photo);
    }

    public void Planifier(Session session, Moto moto, Entretien plan)
    {
        ExecuterAjout(session, """
            INSERT INTO Plans(Plaque,Operation,Releve,Cible,Jour)
            SELECT Plaque,$p1,Compteur,$p2,$p3 FROM Motos WHERE Plaque=$p0 AND $p2>=Compteur
            AND EXISTS(SELECT 1 FROM Comptes WHERE Identifiant=$login AND
                (Administrateur=1 OR Comptes.ProprietaireId=Motos.ProprietaireId))
            ON CONFLICT(Plaque,Operation) DO UPDATE SET Releve=excluded.Releve,Cible=excluded.Cible,Jour=excluded.Jour
            """, moto.Plaque,plan.Type,plan.Prochain,plan.DatePrevue?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
    }

    public void Relever(Session session, string plaque, int km)
    {
        using var db = Connexion();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        VerifierSession(cmd,session);
        if (Version(cmd) != version) throw new ConflitGarageException();
        cmd.CommandText = """
            UPDATE Motos SET Compteur=$km WHERE Plaque=$plaque AND Compteur<$km
            AND EXISTS (SELECT 1 FROM Comptes WHERE Identifiant=$login
                AND (Administrateur=1 OR Comptes.ProprietaireId=Motos.ProprietaireId))
            """;
        cmd.Parameters.AddWithValue("$km",km);
        cmd.Parameters.AddWithValue("$plaque",plaque);
        cmd.Parameters.AddWithValue("$login",session.Identifiant);
        if (cmd.ExecuteNonQuery()!=1) throw new UnauthorizedAccessException();
        cmd.CommandText = "PRAGMA user_version="+(version+1);
        cmd.ExecuteNonQuery();
        transaction.Commit();
        version++;
    }
    public void Sauver(GestionMoto garage, Session session, Moto moto = null)
    {
        using var db = Connexion();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        VerifierSession(cmd,session);
        if (Version(cmd) != version) throw new ConflitGarageException();
        if (session == null) throw new UnauthorizedAccessException();
        if (session.Admin)
        {
            Ecrire(cmd, garage);
            cmd.CommandText = "UPDATE Comptes SET NomComplet=(SELECT Prenom || ' ' || Nom FROM Proprietaires WHERE Id=Comptes.ProprietaireId) WHERE ProprietaireId IN (SELECT Id FROM Proprietaires)";
            cmd.ExecuteNonQuery();
            cmd.CommandText = "UPDATE Comptes SET ProprietaireId=NULL WHERE ProprietaireId NOT IN (SELECT Id FROM Proprietaires)";
            cmd.ExecuteNonQuery();
        }
        else
        {
            // Un utilisateur peut seulement ajouter une intervention à sa moto.
            if (moto == null || !garage.Motos.Contains(moto) || moto.Historique.Count == 0) throw new UnauthorizedAccessException();
            // La fiche indique la moto choisie. La requête vérifie son propriétaire.
            var e = moto.Historique[0];
            cmd.CommandText = """
                INSERT INTO Entretiens
                SELECT NULL, Plaque, $type,$date,$km,$seuil,$cout,$mois,$categorie,$pieces,$atelier,$mecanicien,$notes
                FROM Motos JOIN Comptes USING(ProprietaireId)
                WHERE Identifiant=$login AND Administrateur=0 AND Plaque=$plaque
                """;
            void Param(string nom,object valeur) => cmd.Parameters.AddWithValue("$"+nom,valeur ?? DBNull.Value);
            Param("login", session.Identifiant);
            Param("plaque", moto.Plaque);
            Param("type", e.Type);
            Param("date", e.Date.ToString("O",CultureInfo.InvariantCulture));
            Param("km", e.Km);
            Param("seuil", e.Prochain);
            Param("cout", e.Cout.ToString(CultureInfo.InvariantCulture));
            Param("mois", e.IntervalleMois);
            Param("categorie", e.Categorie);
            Param("pieces", e.Pieces);
            Param("atelier", e.Garage);
            Param("mecanicien", e.Mecanicien);
            Param("notes", e.Notes);
            if (cmd.ExecuteNonQuery() != 1) throw new UnauthorizedAccessException();
            cmd.CommandText = "DELETE FROM Plans WHERE Plaque=$plaque AND Operation=$type";
            cmd.ExecuteNonQuery();
            cmd.CommandText = "UPDATE Motos SET Compteur=MAX(Compteur,$km) WHERE Plaque=$plaque";
            cmd.ExecuteNonQuery();
            cmd.CommandText = "PRAGMA user_version="+(version+1);
            cmd.ExecuteNonQuery();
        }
        transaction.Commit();
        version++;
    }
    // Pour ce petit garage, on enregistre les trois collections ensemble.
    void Ecrire(SqliteCommand cmd, GestionMoto garage)
    {
        void Executer(string sql, params object[] valeurs)
        {
            cmd.Parameters.Clear();
            cmd.CommandText = sql;
            for (int i=0; i<valeurs.Length; i++)
                cmd.Parameters.AddWithValue("$p"+i, valeurs[i] ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }
        Executer("DELETE FROM Entretiens; DELETE FROM Motos; DELETE FROM Proprietaires;");
        foreach (var p in garage.Proprietaires)
            Executer("INSERT INTO Proprietaires VALUES($p0,$p1,$p2,$p3)",p.Id,p.Nom,p.Prenom,p.Telephone);
        foreach (var m in garage.Motos)
        {
            Executer("INSERT INTO Motos VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
                m.Plaque,m.Marque,m.Modele,m.Annee,m.Compteur,m.ProprietaireId,m.Photo);
            foreach (var p in m.Plans)
                Executer("INSERT INTO Plans VALUES($p0,$p1,$p2,$p3,$p4)",m.Plaque,p.Type,p.Km,p.Prochain,
                    p.DatePrevue?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
            foreach (var e in System.Linq.Enumerable.Reverse(m.Historique))
                Executer("INSERT INTO Entretiens VALUES(NULL,$p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11)",
                    m.Plaque,e.Type,e.Date.ToString("O",CultureInfo.InvariantCulture),e.Km,e.Prochain,
                    e.Cout.ToString(CultureInfo.InvariantCulture),e.IntervalleMois,e.Categorie,e.Pieces,e.Garage,e.Mecanicien,e.Notes);
        }
        Executer("PRAGMA user_version = " + (version+1));
    }
}
