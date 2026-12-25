-- Schéma de sportmanager_multi. Rejouable sans risque (IF NOT EXISTS).

CREATE TABLE IF NOT EXISTS utilisateurs (
    id_utilisateur INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    pseudo         VARCHAR(30)  NOT NULL UNIQUE,
    mot_de_passe   VARCHAR(255) NOT NULL,              -- haché, jamais en clair
    est_admin      BOOLEAN      NOT NULL DEFAULT FALSE,
    date_creation  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS blessures (
    id_blessure INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    type        VARCHAR(50) NOT NULL,
    penalite    INT         NOT NULL                   -- négative
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Un manager = une équipe (UNIQUE). id_utilisateur NULL = équipe de l'IA.
CREATE TABLE IF NOT EXISTS equipes (
    id_equipe      INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    nom            VARCHAR(50) NOT NULL,
    id_utilisateur INT NULL UNIQUE,
    FOREIGN KEY (id_utilisateur) REFERENCES utilisateurs (id_utilisateur) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Un joueur appartient à une seule équipe, donc à un seul manager.
CREATE TABLE IF NOT EXISTS joueurs (
    id_joueur       INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    id_equipe       INT         NOT NULL,
    nom             VARCHAR(50) NOT NULL,
    poste           VARCHAR(20) NOT NULL,
    defense         INT         NOT NULL,
    attaque         INT         NOT NULL,
    vitesse         INT         NOT NULL,
    endurance       INT         NOT NULL,
    buts_marques    INT         NOT NULL DEFAULT 0,
    titulaire       BOOLEAN     NOT NULL DEFAULT FALSE,
    id_blessure     INT         NULL,
    matchs_restants INT         NOT NULL DEFAULT 0,
    FOREIGN KEY (id_equipe)   REFERENCES equipes (id_equipe) ON DELETE CASCADE,
    FOREIGN KEY (id_blessure) REFERENCES blessures (id_blessure)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS matchs (
    id_match   INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    mode       VARCHAR(10) NOT NULL,                   -- IA ou JOUEUR
    id_equipe1 INT         NOT NULL,
    id_equipe2 INT         NOT NULL,
    score1     INT         NOT NULL,
    score2     INT         NOT NULL,
    date_match DATETIME    NOT NULL,                   -- UTC
    FOREIGN KEY (id_equipe1) REFERENCES equipes (id_equipe) ON DELETE CASCADE,
    FOREIGN KEY (id_equipe2) REFERENCES equipes (id_equipe) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS buts_match (
    id        INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    id_match  INT     NOT NULL,
    id_joueur INT     NOT NULL,
    mi_temps  TINYINT NOT NULL,
    FOREIGN KEY (id_match)  REFERENCES matchs (id_match)   ON DELETE CASCADE,
    FOREIGN KEY (id_joueur) REFERENCES joueurs (id_joueur) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS blessures_match (
    id          INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    id_match    INT NOT NULL,
    id_joueur   INT NOT NULL,
    id_blessure INT NOT NULL,
    FOREIGN KEY (id_match)    REFERENCES matchs (id_match)       ON DELETE CASCADE,
    FOREIGN KEY (id_joueur)   REFERENCES joueurs (id_joueur)     ON DELETE CASCADE,
    FOREIGN KEY (id_blessure) REFERENCES blessures (id_blessure)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS salons (
    id_salon      INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    nom           VARCHAR(50) NOT NULL,
    statut        VARCHAR(10) NOT NULL DEFAULT 'OUVERT',  -- OUVERT, COMPLET, TERMINE, ANNULE
    id_hote       INT         NOT NULL,
    id_invite     INT         NULL,
    hote_pret     BOOLEAN     NOT NULL DEFAULT FALSE,
    invite_pret   BOOLEAN     NOT NULL DEFAULT FALSE,
    id_match      INT         NULL,
    date_activite DATETIME    NOT NULL,                   -- UTC
    FOREIGN KEY (id_hote)   REFERENCES utilisateurs (id_utilisateur) ON DELETE CASCADE,
    FOREIGN KEY (id_invite) REFERENCES utilisateurs (id_utilisateur) ON DELETE CASCADE,
    FOREIGN KEY (id_match)  REFERENCES matchs (id_match)             ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
