-- Données initiales : blessures et équipes de l'IA, reprises de l'ancienne base sportmanager.
-- Les joueurs partagés entre plusieurs équipes ont été dupliqués.

INSERT INTO blessures (id_blessure, type, penalite) VALUES
(1, 'fracture', -12),
(2, 'malade', -11),
(3, 'trouble de la vision', -20),
(4, 'tendinite', -18),
(5, 'entorse', -5),
(6, 'tournis', -5),
(7, 'poignet cassé', -10),
(8, 'aveugle', -25),
(9, 'déchirure musculaire', -16),
(10, 'contusion musculaire', -16),
(11, 'léger saignement', -4),
(12, 'moyen saignement', -8),
(13, 'gros saignement', -12),
(14, 'hémorragie', -16),
(15, 'ongle cassé', -1),
(16, 'mort', -30);

INSERT INTO equipes (id_equipe, nom, id_utilisateur) VALUES
(1, 'Karkois', NULL),
(2, 'Nouilles', NULL),
(3, 'Tourtes', NULL),
(4, 'Les boug', NULL);

INSERT INTO joueurs (id_equipe, nom, poste, defense, attaque, vitesse, endurance, titulaire) VALUES
(1, 'Nicole', 'Poursuiveur', 51, 81, 78, 59, TRUE),
(1, 'Koala', 'Poursuiveur', 42, 68, 69, 61, TRUE),
(1, 'Mouna', 'Poursuiveur', 42, 82, 57, 36, TRUE),
(1, 'Mimi', 'Batteur', 68, 41, 41, 49, TRUE),
(1, 'Boubou', 'Batteur', 60, 47, 22, 69, TRUE),
(1, 'Mathéo', 'Gardien', 74, 28, 39, 76, TRUE),
(1, 'Zboubator', 'Attrapeur', 38, 61, 77, 77, TRUE),
(2, 'Nomad', 'Poursuiveur', 78, 83, 100, 70, TRUE),
(2, 'OuiOui', 'Poursuiveur', 42, 84, 90, 62, TRUE),
(2, 'Mbappé', 'Poursuiveur', 44, 97, 76, 72, TRUE),
(2, 'François Hollande', 'Batteur', 88, 44, 66, 82, TRUE),
(2, 'Aragog', 'Batteur', 1, 1, 1, 1, TRUE),
(2, 'Mathilde', 'Gardien', 81, 34, 37, 65, TRUE),
(2, 'Oscar', 'Attrapeur', 65, 73, 87, 63, TRUE),
(3, 'Nicole', 'Poursuiveur', 51, 81, 78, 59, TRUE),
(3, 'Koala', 'Poursuiveur', 42, 68, 69, 61, TRUE),
(3, 'Mouna', 'Poursuiveur', 42, 82, 57, 36, TRUE),
(3, 'Gobeur', 'Batteur', 61, 29, 46, 76, TRUE),
(3, 'Mimi', 'Batteur', 68, 41, 41, 49, TRUE),
(3, 'Mathéo', 'Gardien', 74, 28, 39, 76, TRUE),
(3, 'Oscar', 'Attrapeur', 65, 73, 87, 63, TRUE),
(4, 'AAAAAAAAAH', 'Poursuiveur', 1, 1, 1, 1, TRUE),
(4, 'Mbappé', 'Poursuiveur', 44, 97, 76, 72, TRUE),
(4, 'OuiOui', 'Poursuiveur', 42, 84, 90, 62, TRUE),
(4, 'nick', 'Batteur', 1, 1, 1, 1, TRUE),
(4, 'koko', 'Batteur', 1, 1, 1, 1, TRUE),
(4, 'monique', 'Gardien', 1, 1, 1, 1, TRUE),
(4, 'Adolphin', 'Attrapeur', 1, 1, 1, 1, TRUE);
