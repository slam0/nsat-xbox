# nSat na Xbox One / Series X|S

Odtwarzacz list TV M3U/M3U8 (aplikacja UWP, C#).

## Instalacja z Maca (bez Windowsa)
1. Załóż na github.com nowe repozytorium i wyślij do niego zawartość tego folderu przez GitHub Desktop.
   Folder `.github` jest w Finderze ukryty (pokazuje go Cmd+Shift+.) i musi trafić do repozytorium.
2. W zakładce Actions poczekaj na zielony wynik i pobierz artefakt `nSat-Xbox-paczka`.
3. Na Xboxie zainstaluj "Xbox Dev Mode", aktywuj konsolę w Partner Center i przełącz ją w Developer Mode.
4. W Dev Home włącz Remote Access, ustaw login i hasło, potem na Macu otwórz w przeglądarce
   adres konsoli (https://IP:11443) i zaakceptuj ostrzeżenie o certyfikacie.
5. W Device Portal wybierz "Add", wskaż plik .msix lub .appx nSat, a jako zależności
   pliki x64 z folderu Dependencies.

## Budowanie na Windows

### Czego potrzebujesz
- PC z Windows 10/11 i Visual Studio 2022 z obsługą tworzenia aplikacji UWP
  (w instalatorze: "WinUI application development" / "Universal Windows Platform", zależnie od wersji)
  oraz Windows SDK 10.0.19041
- Xbox i PC w tej samej sieci
- konto programisty w Partner Center (dla osób prywatnych rejestracja jest darmowa)

### Uruchomienie na konsoli
1. Na Xboxie zainstaluj ze Sklepu "Xbox Dev Mode", aktywuj konsolę kodem w Partner Center
   i przełącz ją w Developer Mode.
2. W Dev Home włącz Remote Access / Visual Studio i zanotuj adres IP konsoli.
3. Na PC otwórz nSat.sln, wybierz konfigurację Debug, platformę x64, cel "Remote Machine".
4. We właściwościach projektu (Debug) wpisz IP konsoli, uwierzytelnianie "Universal (Unencrypted Protocol)".
5. Naciśnij F5. Przy pierwszym razie Visual Studio poprosi o PIN z Dev Home
   (przycisk "Show Visual Studio pin").

Najpierw możesz sprawdzić aplikację na samym PC: cel "Local Machine" (wymaga włączonego trybu dewelopera w Windows).

## Sterowanie
| Pad | Działanie |
|---|---|
| A | odtwórz; drugi raz na tym samym kanale: pełny ekran |
| B | wyjście z pełnego ekranu |
| Y | dodaj / usuń z ulubionych |
| X | wyszukiwarka |
| Widok | tylko ulubione |
| Góra/dół, LB/RB (pełny ekran) | zmiana kanału |

## Ograniczenia
- Najpewniej działają strumienie HLS (.m3u8) z H.264 i AAC. Surowe strumienie MPEG-TS,
  RTMP i RTSP mogą się nie odtworzyć.
- Listę wczytuje się z adresu http(s), nie z pliku na pendrive.
- Ustawienia #EXTVLCOPT (np. własny User-Agent) są pomijane.
