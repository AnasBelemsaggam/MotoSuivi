using System;
using System.Globalization;
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace MotoSuivi;

public sealed partial class GarageSqlite
{
    // Toutes les écritures personnelles vérifient le lien entre le compte et la moto.
    const string MaMoto = "Plaque=$p0 AND ProprietaireId=(SELECT ProprietaireId FROM Comptes WHERE Identifiant=$login AND Administrateur=0 AND Actif=1)";

    public void ModifierMoto(Session s, Moto m) =>
        ExecuterAjout(s, "UPDATE Motos SET Marque=$p1,Modele=$p2,Annee=$p3,Compteur=$p4,Photo=$p5 WHERE "+MaMoto,
            m.Plaque,m.Marque,m.Modele,m.Annee,m.Compteur,m.Photo);

    public void ModifierEntretien(Session s,string plaque,long id,Entretien e) =>
        ExecuterAjout(s, """
            UPDATE Entretiens SET Operation=$p2,Jour=$p3,Km=$p4,Prochain=$p5,Cout=$p6,Mois=$p7,
                Categorie=$p8,Pieces=$p9,Garage=$p10,Mecanicien=$p11,Notes=$p12
            WHERE Id=$p1 AND Plaque=$p0 AND EXISTS(SELECT 1 FROM Motos WHERE
            """ + " "+MaMoto+" AND Compteur >= $p4)",
            plaque,id,e.Type,e.Date.ToString("O",CultureInfo.InvariantCulture),e.Km,e.Prochain,
            e.Cout.ToString(CultureInfo.InvariantCulture),e.IntervalleMois,e.Categorie,e.Pieces,e.Garage,e.Mecanicien,e.Notes);

    public void SupprimerEntretien(Session s,string plaque,long id) =>
        ExecuterAjout(s,"DELETE FROM Entretiens WHERE Id=$p1 AND Plaque=$p0 AND EXISTS(SELECT 1 FROM Motos WHERE "+MaMoto+")",plaque,id);

    public void AnnulerPlan(Session s,string plaque,string operation) =>
        ExecuterAjout(s,"DELETE FROM Plans WHERE Plaque=$p0 AND Operation=$p1 AND (EXISTS(SELECT 1 FROM Motos WHERE "+MaMoto+
            ") OR EXISTS(SELECT 1 FROM Comptes WHERE Identifiant=$login AND Administrateur=1))",plaque,operation);
}

public partial class Comptes
{
    public System.Collections.Generic.List<string> ListeComptes(Session session)
    {
        if (!session.Admin) throw new UnauthorizedAccessException();
        using var db=Ouvrir();
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT c.Identifiant,c.Administrateur,p.Prenom,p.Nom,COUNT(m.Plaque)
            FROM Comptes c LEFT JOIN Proprietaires p ON p.Id=c.ProprietaireId
            LEFT JOIN Motos m ON p.Id=m.ProprietaireId
            GROUP BY c.Identifiant ORDER BY c.Administrateur DESC,c.Identifiant
            """;
        var lignes=new System.Collections.Generic.List<string>();
        using var r=cmd.ExecuteReader();
        while(r.Read())
            lignes.Add(r.GetBoolean(1) ? $"{r[0]}    •    Administrateur" :
                $"{r[0]}    •    {r[2]} {r[3]}    •    Motos   {r[4]}");
        return lignes;
    }

    public (byte[] photo,string lus) Preferences(Session s)
    {
        using var db=Ouvrir();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT Avatar,Lectures FROM Preferences WHERE Login=$login";
        cmd.Parameters.AddWithValue("$login",s.Identifiant);
        using var r=cmd.ExecuteReader();
        return r.Read() ? (r[0] as byte[],r[1] as string ?? "") : (null,"");
    }

    public void Lire(Session s,string liste)
    {
        using var db=Ouvrir();
        using var cmd=db.CreateCommand();
        cmd.CommandText="INSERT INTO Preferences(Login,Lectures) VALUES($login,$liste) ON CONFLICT(Login) DO UPDATE SET Lectures=excluded.Lectures";
        cmd.Parameters.AddWithValue("$login",s.Identifiant);
        cmd.Parameters.AddWithValue("$liste",liste);
        cmd.ExecuteNonQuery();
    }

    public Session Profil(Session s,string prenom,string nom,string tel,byte[] photo,string actuel,string nouveau)
    {
        if(s.Admin || string.IsNullOrWhiteSpace(prenom) || string.IsNullOrWhiteSpace(nom))
            throw new ArgumentException("Indiquez votre nom et votre prénom.");
        if(nouveau.Length>0)
        {
            Connecter(s.Identifiant,actuel);
            if(nouveau.Length!=10 || string.IsNullOrWhiteSpace(nouveau)) throw new ArgumentException("Le mot de passe doit contenir 10 caractères.");
        }
        using var db=Ouvrir();
        using var transaction=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=transaction;
        cmd.CommandText="PRAGMA user_version";
        int version=Convert.ToInt32(cmd.ExecuteScalar());
        cmd.Parameters.AddWithValue("$login",s.Identifiant);
        cmd.Parameters.AddWithValue("$nom",nom);
        cmd.Parameters.AddWithValue("$prenom",prenom);
        cmd.Parameters.AddWithValue("$tel",tel);
        cmd.Parameters.AddWithValue("$photo",(object)photo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$complet",prenom+" "+nom);
        cmd.CommandText="UPDATE Proprietaires SET Nom=$nom,Prenom=$prenom,Telephone=$tel WHERE Id=(SELECT ProprietaireId FROM Comptes WHERE Identifiant=$login AND Administrateur=0)";
        if(cmd.ExecuteNonQuery()!=1) throw new ArgumentException("Aucun propriétaire associé.");
        cmd.CommandText="UPDATE Comptes SET NomComplet=$complet WHERE Identifiant=$login";
        cmd.ExecuteNonQuery();
        if(nouveau.Length>0)
        {
            var sel=RandomNumberGenerator.GetBytes(16);
            cmd.CommandText="UPDATE Comptes SET Sel=$sel,Empreinte=$hash,Iterations=$n WHERE Identifiant=$login";
            cmd.Parameters.AddWithValue("$sel",sel);
            cmd.Parameters.AddWithValue("$hash",Empreinte(nouveau,sel,Iterations));
            cmd.Parameters.AddWithValue("$n",Iterations);
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText="INSERT INTO Preferences(Login,Avatar) VALUES($login,$photo) ON CONFLICT(Login) DO UPDATE SET Avatar=excluded.Avatar";
        cmd.ExecuteNonQuery();
        cmd.CommandText="PRAGMA user_version="+(version+1);
        cmd.ExecuteNonQuery();
        transaction.Commit();
        return s with {NomComplet=prenom+" "+nom};
    }
}
