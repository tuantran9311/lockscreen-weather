# Lockscreen Weather

[English](../../README.md) · **Français** · [Deutsch](README.de.md) · [Русский](README.ru.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-Hans.md) · [繁體中文](README.zh-Hant.md) · [Tiếng Việt](README.vi.md)

> Traduction automatique, pas encore relue par un locuteur natif. En cas de différence, la [version anglaise](../../README.md) fait foi.

Widgets météo pour l’écran de verrouillage de Windows 11. Jusqu’à 4 lieux, sans compte.

![Quatre cartes météo sur l’écran de verrouillage de Windows 11](../images/lock-screen.png)

![La fenêtre de l’application : météo actuelle, prochaines 24 heures et prochains jours](../images/weather.png)

*Lieux donnés à titre d’exemple. Le fond de l’écran de verrouillage a été remplacé par un fond uni. Interface en anglais.*

- Un widget par lieu, jusqu’à 4 lieux.
- Chaque carte affiche la température, l’état du ciel et les détails de votre choix : maximum/minimum, risque de pluie, ressenti, humidité, vent, pression, UV, lever/coucher du soleil.
- Une fenêtre d’application avec la météo actuelle, les prochaines 24 heures et jusqu’à 10 jours.
- 9 langues : anglais, français, allemand, russe, japonais, coréen, chinois simplifié, chinois traditionnel et vietnamien.
- Pas de publicité, pas de suivi, pas de serveur à nous. Voir [PRIVACY.md](../../PRIVACY.md) (en anglais).

> C’est une première version (0.9). Elle a été testée sur un seul PC, avec Windows 11 26H2 (build 26300). Vos retours sur d’autres versions sont les bienvenus.

## Installation

Il vous faut Windows 11 (x64) avec les widgets d’écran de verrouillage, et deux composants gratuits de Microsoft. Le programme d’installation vérifie leur présence et donne le lien de ceux qui manquent.

- [.NET 10 Runtime (x64)](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)
- [Windows App Runtime 2.7 (x64)](https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe)

1. Téléchargez `LockscreenWeather-Setup-…-x64.exe` depuis [Releases](../../../../releases).
2. Facultatif : vérifiez le fichier. Dans PowerShell, lancez `Get-FileHash .\LockscreenWeather-Setup-*.exe` et comparez le résultat avec le SHA-256 de la page de publication.
3. Lancez le programme d’installation. Le fichier `.exe` n’est pas signé : Windows SmartScreen peut donc afficher un avertissement. Si le SHA-256 correspond, choisissez **Informations complémentaires → Exécuter quand même**.
4. Décidez si vous faites confiance au certificat (voir ci-dessous), puis terminez l’installation.

### À propos du certificat

Windows n’installe un paquet d’application que s’il fait confiance au certificat qui l’a signé. Ce projet utilise son propre certificat, qui n’a pas été acheté à une autorité de certification. Le programme d’installation vous demande donc votre accord :

- Si vous acceptez, le certificat est ajouté aux **Personnes autorisées** (Trusted People) pour tous les comptes de ce PC. Windows acceptera alors toute application signée avec lui. Il n’est jamais ajouté aux autorités racines de confiance.
- Si vous refusez, l’installation s’arrête et rien n’est installé.
- La désinstallation de l’application supprime le certificat.

Thumbprint: `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`

## Configuration

1. Ouvrez **Lockscreen Weather** depuis le menu Démarrer, choisissez **Modifier les widgets**, ajoutez vos lieux et enregistrez.
2. Ouvrez **Paramètres → Personnalisation → Écran de verrouillage → Widgets** dans Windows, puis ajoutez un widget.
3. Ajoutez le widget **Weather** de **Lockscreen Weather**, une fois par lieu. Microsoft a un widget du même nom ; le nôtre montre un soleil jaune sur un carré bleu.
4. Appuyez sur **Win+L** pour voir le résultat.

Le premier widget ajouté affiche le lieu 1, le deuxième le lieu 2, et ainsi de suite. L’écran de verrouillage peut contenir 4 widgets au total, toutes applications confondues.

| ![Modification des widgets : lieux](../images/edit-places.png) | ![Modification des widgets : apparence de la carte](../images/edit-appearance.png) |
|---|---|

### Paramètres

La page **Paramètres** contient la langue, le thème, l’intervalle d’actualisation et les unités.

| ![La page des paramètres](../images/settings.png) | ![La liste des 9 langues](../images/languages.png) | ![La page des paramètres en japonais](../images/settings-ja.png) |
|---|---|---|

## Mise à jour et désinstallation

**Mise à jour :** lancez le programme d’installation plus récent. Vos lieux et vos widgets épinglés sont conservés.

**Désinstallation :** dans **Paramètres → Applications → Applications installées**, supprimez **Lockscreen Weather (setup)**. Cela supprime l’application, ses données et le certificat. .NET et Windows App Runtime restent, car d’autres applications peuvent les utiliser.

Si vous désinstallez puis réinstallez l’application, vous devrez épingler à nouveau les widgets.

## Problèmes possibles

| Ce que vous voyez | Que faire |
|---|---|
| Un widget n’a plus de nom ou d’icône dans les Paramètres Windows | Fermez les Paramètres et rouvrez la page. Si cela ne suffit pas, supprimez le widget et ajoutez-le à nouveau. |
| La carte indique qu’il n’y a aucun lieu pour cet emplacement | Vous avez plus de widgets que de lieux. Ajoutez un lieu dans l’application ou supprimez un widget. |
| « Ancien », « Hors ligne » ou « Erreur données » | La carte garde les dernières données reçues et affiche leur heure. Tout rentre dans l’ordre à la prochaine actualisation réussie. |
| Des caractères chinois de style japonais sur l’écran de verrouillage | Voir ci-dessous. |

**Limites connues**

- Dans Windows, le widget s’appelle toujours « Weather », quelle que soit la langue.
- Sur le PC de test, qui a le japonais parmi ses langues Windows, les cartes en chinois utilisent les formes japonaises des caractères. Le texte reste lisible, mais quelques traits diffèrent. Les PC configurés en chinois l’affichent probablement correctement ; nous n’avons pas pu le vérifier.
- Les traductions n’ont pas été relues par des locuteurs natifs. Les corrections sont les bienvenues.
- Les sources qui demandent votre propre clé d’API sont dans le code mais désactivées, car elles n’ont pas été testées avec de vrais comptes.

## Données météo

- [Open-Meteo](https://open-meteo.com/) est la source principale (CC BY 4.0). La recherche de lieux utilise aussi Open-Meteo, avec les données de [GeoNames](https://www.geonames.org/).
- [MET Norway](https://api.met.no/) prend le relais quand Open-Meteo est indisponible (CC BY 4.0).

**L’API gratuite d’Open-Meteo est réservée à un usage non commercial.** La licence MIT couvre le code de ce projet, pas les données météo.

Les prévisions peuvent être fausses. Ne vous fiez pas à cette application pour des décisions de sécurité.

## Aide et contributions

Signalez les bugs et proposez des améliorations dans [Issues](../../../../issues). Pour compiler l’application ou corriger une traduction, voir [CONTRIBUTING.md](../../CONTRIBUTING.md). Pour les problèmes de sécurité, voir [SECURITY.md](../../SECURITY.md). Ces documents sont en anglais.

## Licence

[MIT](../../LICENSE). Les icônes météo sont des Fluent Emoji de Microsoft, également sous licence MIT. Détails : [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

Ce projet n’est affilié ni à Microsoft, ni à Open-Meteo, ni à MET Norway.
