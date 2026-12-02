# 🥕 Spiżarnia

**Prywatna spiżarnia domowa w przeglądarce.** Śledź zapasy, planuj zakupy i gotuj z tego, co naprawdę masz w kuchni.

![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![Blazor](https://img.shields.io/badge/Blazor-Server-5C2D91)
![SQLite](https://img.shields.io/badge/SQLite-3-003B57)
![Status](https://img.shields.io/badge/status-dzia%C5%82aj%C4%85cy-2F6B4F)

Aplikacja powstała jako przepisanie domowej aplikacji .NET MAUI na nowoczesną aplikację webową. Działa na prywatnym serwerze i jest dostępna przez Tailscale — bez chmury, bez subskrypcji i bez wysyłania danych kuchennych do zewnętrznych usług.

---

## Spis treści

- [Funkcje](#-funkcje)
- [Stos technologiczny](#-stos-technologiczny)
- [Architektura](#-architektura)
- [Szybki start](#-szybki-start)
- [Konfiguracja](#-konfiguracja)
- [Wdrożenie](#-wdrożenie)
- [Kopie zapasowe](#-kopie-zapasowe)
- [Bezpieczeństwo](#-bezpieczeństwo)
- [Struktura projektu](#-struktura-projektu)
- [Model danych](#-model-danych)
- [Rozwój projektu](#-rozwój-projektu)
- [Znane uwagi](#-znane-uwagi)

---

## ✨ Funkcje

### Spiżarnia
- Produkty w spiżarni, lodówce i zamrażarce — jedna wspólna lista.
- Ilość, jednostka, kategoria, data zakupu, data ważności i notatki.
- Automatyczne sortowanie po terminie ważności i czytelne oznaczenia: świeże, wkrótce, pilne, przeterminowane.
- Szybkie filtry statystyk i wyszukiwanie po nazwie.
- Dodawanie i edycja w panelu bocznym, z podpowiedzią dopasowania do przepisów.

### Lista zakupów
- Dodawanie pojedynczych pozycji z autouzupełnianiem nazw ze spiżarni.
- Łączenie duplikatów (ta sama nazwa i jednostka) przez sumowanie ilości.
- Odhaczanie kupionych produktów, grupowanie i pasek postępu.
- Przenoszenie kupionych pozycji do spiżarni z wyborem miejsca przechowywania i terminu ważności.
- Czyszczenie kupionych lub całej listy.

### Przepisy
- Wyszukiwanie przepisów w [TheMealDB](https://www.themealdb.com) na podstawie składników ze spiżarni.
- Ocena pokrycia: **Masz wszystko** (0 braków), **Prawie masz** (1–2 braki) oraz procent dopasowania.
- Karty przepisów z listą brakujących składników i jednym kliknięciem dodającym je do zakupów.
- Szczegóły przepisu: zdjęcie, lista składników z odhaczaniem, numerowana instrukcja, źródło i film YouTube.
- Polskie nazwy produktów tłumaczone na angielskie składniki TheMealDB.
- Pamięć podręczna przepisów w SQLite (7 dni) ograniczająca liczbę zapytań do API.

### Dopasowanie składników
- Wbudowany słownik około 300 polskich nazw → angielskie składniki.
- Normalizacja polskich znaków, nawiasów, procentów i liczby mnogiej.
- Własne aliasy użytkownika mają pierwszeństwo przed słownikiem.
- Ręczny edytor dopasowań z podglądem statusu: automatyczne / własne / brak.
- Opcjonalny asystent AI (**Groq**) do rozpoznawania nietypowych nazw; klucz jest szyfrowany na serwerze.

### Konto i gospodarstwo domowe
- Logowanie i rejestracja przez ASP.NET Identity.
- Wspólna baza dla wszystkich domowników.
- Pierwsze konto tworzy gospodarstwo; kolejne konta dodaje zalogowany użytkownik z poziomu `/konto`.
- Zmiana hasła i wylogowanie.

### Dodatki
- Interfejs w języku polskim, w pełni responsywny — telefon, tablet i desktop.
- Nowoczesny, kuchenny motyw: krem, zieleń, terakota i musztarda.
- Instalowalna aplikacja webowa (manifest + ikony PWA).
- Eksport i import danych w formacie JSON.
- Endpoint `/health` do monitoringu.
- Obraz Docker i konfiguracja pod Tailscale Serve.

---

## 🧱 Stos technologiczny

| Warstwa | Technologia |
|---|---|
| Framework | .NET 10, Blazor Web App (Interactive Server) |
| UI | Razor Components, własny system CSS, SVG icons |
| Dane | EF Core 10, SQLite |
| Uwierzytelnianie | ASP.NET Core Identity (cookies) |
| Zewnętrzne API | TheMealDB, opcjonalnie Groq |
| Hosting | Docker / dowolny host .NET 10 |
| Dostęp zdalny | Tailscale Serve (HTTPS w sieci tailnet) |

Brak Bootstrapa i frameworków JS — interfejs jest lekki, a cała logika działa po stronie serwera.

---

## 🏗 Architektura

```
┌─────────────────────────────┐
│  Telefon / laptop           │
│  przeglądarka + PWA         │
└──────────────┬──────────────┘
               │ HTTPS (Tailscale)
┌──────────────▼──────────────┐
│  Tailscale Serve            │
│  terminacja TLS, proxy      │
└──────────────┬──────────────┘
               │ HTTP :8090 (host)
┌──────────────▼──────────────┐
│  Blazor Server (.NET 10)    │
│  Identity + komponenty UI   │
│  ┌───────────────────────┐  │
│  │ Serwisy domenowe      │  │
│  │ Pantry / Shopping     │  │
│  │ Recipes / Mapper      │  │
│  │ Groq / Backup         │  │
│  └──────────┬────────────┘  │
└─────────────┼───────────────┘
              │ EF Core
┌─────────────▼───────────────┐
│  SQLite: Data/pantry.db     │
│  + App_Data/keys (DPAPI)    │
└─────────────────────────────┘
```

Kluczowe decyzje:

- **Blazor Server** — jeden kod C#, natychmiastowe aktualizacje i prosty deployment na domowym serwerze.
- **SQLite** — zero konfiguracji, jeden plik bazy, łatwe kopie zapasowe.
- **Identity** — gotowe, sprawdzone uwierzytelnianie bez zewnętrznego dostawcy.
- **Server-side API** — klucz Groq i zapytania do TheMealDB nie są ujawniane przeglądarce.
- **Globalny render interaktywny bez prerenderingu** — brak migotania i podwójnych zapytań do bazy.

---

## 🚀 Szybki start

### Wymagania

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (projekt pinuje `10.0.202`, ale działa też nowszy 10.0.x)
- opcjonalnie Docker + Docker Compose

### Uruchomienie lokalne

```bash
git clone https://github.com/filipmacek-tn/PantryApp.git
cd PantryApp

dotnet restore
dotnet run
```

Aplikacja będzie dostępna pod adresem wyświetlonym w konsoli (domyślnie `http://localhost:5171`).

Przy pierwszym uruchomieniu:

1. Migracje EF Core są stosowane automatycznie.
2. Tworzone są domyślne kategorie (Produkty, Nabiał, Mięso i ryby itd.).
3. Otwórz `/Account/Register` i utwórz **pierwsze konto**.
4. Kolejnych domowników dodasz w `/konto` → **Dodaj domownika**.

> Baza zostanie utworzona w `Data/pantry.db`, a klucze ochrony danych w `App_Data/keys`.

### Build i weryfikacja

```bash
dotnet build
curl http://localhost:5171/health
```

Oczekiwana odpowiedź:

```json
{"status":"ok","at":"..."}
```

---

## ⚙️ Konfiguracja

Podstawowa konfiguracja znajduje się w `appsettings.json`. W środowisku produkcyjnym użyj zmiennych środowiskowych (separator `__`).

| Klucz | Domyślnie | Opis |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `Data Source=Data/pantry.db;Cache=Shared` | Ścieżka do bazy SQLite |
| `DataProtection:KeysPath` | `App_Data/keys` | Katalog kluczy szyfrujących (musi być trwały) |
| `Recipes:MaxDetails` | `180` | Maksymalna liczba szczegółów przepisów pobieranych podczas wyszukiwania |
| `Groq:Model` | `llama-3.1-8b-instant` | Model używany do opcjonalnego dopasowania AI |

Przykład:

```bash
export ConnectionStrings__DefaultConnection="Data Source=/var/lib/pantry/pantry.db;Cache=Shared"
export DataProtection__KeysPath="/var/lib/pantry/keys"
export Recipes__MaxDetails="120"
```

### Klucz Groq (opcjonalnie)

1. Wygeneruj bezpłatny klucz na [console.groq.com/keys](https://console.groq.com/keys).
2. Zaloguj się do aplikacji i przejdź do **Ustawienia → Asystent AI**.
3. Wklej klucz i zapisz, a następnie użyj **Testuj połączenie**.

Klucz jest szyfrowany przez ASP.NET Data Protection i przechowywany w bazie. Jest wspólny dla całego gospodarstwa. Do Groq wysyłane są wyłącznie nazwy produktów — bez ilości, dat, notatek i danych konta.

Bez klucza aplikacja nadal działa: korzysta ze słownika offline i zapisanych aliasów.

---

## 🐳 Wdrożenie

### Docker Compose (zalecane)

```bash
mkdir -p data app-data
cp .env.example .env   # opcjonalnie: ustaw inny PANTRY_PORT
docker compose up -d --build
```

Kontener jest dostępny wyłącznie na `127.0.0.1:8090` (domyślnie). Port wewnętrzny kontenera pozostaje `8080`; zmieniasz tylko port hosta przez `PANTRY_PORT` w `.env` lub jednorazowo:

```bash
PANTRY_PORT=8181 docker compose up -d
```

Dane są trwałe dzięki wolumenom:

- `./data` → baza SQLite,
- `./app-data` → klucze Data Protection.

Możesz użyć dowolnego wolnego portu z zakresu **1024–65535** (np. `8090`, `8181`, `5080`). Sprawdź zajętość przed uruchomieniem:

```bash
ss -ltn | grep -E ':(8090|8181|5080)\b'
```

Unikaj portów zajętych przez inne usługi (często `3000`, `5000`, `5173`, `8000`, `8080`, `8081`, `8443`).

Sprawdzenie:

```bash
curl http://127.0.0.1:8090/health
docker compose logs -f pantry
```

### Tailscale Serve

Zainstaluj Tailscale na serwerze i urządzeniach domowników, a następnie udostępnij aplikację w sieci tailnet:

```bash
tailscale serve --bg 8090
tailscale serve status
```

Tailscale wystawi aplikację pod prywatnym adresem HTTPS (`https://<nazwa-serwera>.<tailnet>.ts.net`). Nie przekierowuj portu 8090 na publiczny internet.

### Uruchomienie bez Dockera (systemd)

```bash
dotnet publish -c Release -o /opt/pantry/publish
```

Przykładowa jednostka `/etc/systemd/system/pantry.service`:

```ini
[Unit]
Description=Spiżarnia
After=network.target

[Service]
WorkingDirectory=/opt/pantry/publish
ExecStart=/usr/bin/dotnet /opt/pantry/publish/PantryWeb.dll
Restart=always
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ASPNETCORE_URLS=http://127.0.0.1:8090
Environment=ConnectionStrings__DefaultConnection=Data Source=/var/lib/pantry/pantry.db;Cache=Shared
Environment=DataProtection__KeysPath=/var/lib/pantry/keys

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now pantry
```

---

## 💾 Kopie zapasowe

### Eksport z aplikacji

**Ustawienia → Dane i kopie → Pobierz JSON** (lub `GET /api/backup`). Plik zawiera:

- produkty i ich kategorie,
- listę zakupów,
- aliasy dopasowań.

Nie zawiera kont użytkowników ani pamięci podręcznej przepisów.

### Import

**Ustawienia → Dane i kopie → Importuj**. Opcja **Zastąp istniejące dane** usuwa obecną spiżarnię, listę i aliasy przed importem; bez niej dane są dopisywane.

### Pełna kopia serwera

Aby odtworzyć całe środowisko (konta, ustawienia, klucz Groq), skopiuj:

```text
Data/pantry.db
App_Data/keys/
```

Zatrzymaj aplikację przed kopiowaniem pliku bazy lub użyj `sqlite3 Data/pantry.db ".backup backup.db"`.

> Utrata `App_Data/keys` wyloguje wszystkich i uniemożliwi odszyfrowanie zapisanego klucza Groq. Klucze należy backupować razem z bazą.

---

## 🔐 Bezpieczeństwo

- Aplikacja jest przeznaczona do prywatnej sieci Tailscale — **nie wystawiaj jej publicznie**.
- Wszystkie strony poza logowaniem i rejestracją wymagają uwierzytelnienia.
- Po utworzeniu pierwszego konta rejestracja jest zamknięta; nowe konta może dodawać tylko zalogowany domownik.
- Formularze Identity korzystają z antiforgery; nagłówki bezpieczeństwa (`nosniff`, `SAMEORIGIN`, referrer policy) są ustawiane globalnie.
- Klucz Groq jest szyfrowany przez Data Protection i nigdy nie jest wysyłany do przeglądarki.
- Aplikacja nie zawiera analityki ani zewnętrznych skryptów.
- Połączenia wychodzące: TheMealDB (przepisy) oraz opcjonalnie Groq (nazwy produktów).
- Forwarded headers są zaufane tylko lokalnemu proxy. Jeśli zmienisz topologię sieci (np. Tailscale w kontenerze), dostosuj `Program.cs`.

---

## 📁 Struktura projektu

```text
PantryWeb/
├── Components/
│   ├── Account/              # logowanie, rejestracja, Identity
│   ├── Layout/               # MainLayout, AuthLayout
│   ├── Pages/                # Home, Shopping, Recipes, Settings, Mapping...
│   └── Shared/               # Icon, Modal, RecipeCard, sheets, toasts
├── Data/
│   ├── Migrations/           # migracje EF Core
│   ├── ApplicationDbContext.cs
│   ├── ApplicationUser.cs
│   └── DbSeeder.cs
├── Models/                   # Ingredient, Category, ShoppingListItem...
├── Resources/
│   └── ingredient_map.json   # słownik PL → EN (embedded)
├── Services/
│   ├── PantryService.cs
│   ├── ShoppingService.cs
│   ├── RecipeService.cs
│   ├── RecipeSearchService.cs
│   ├── RecipeShoppingService.cs
│   ├── IngredientMapper.cs
│   ├── GroqIngredientMatcher.cs
│   ├── SettingsService.cs
│   ├── BackupService.cs
│   ├── MeasureParser.cs
│   ├── ToastService.cs
│   └── DialogService.cs
├── wwwroot/
│   ├── app.css               # system designu
│   ├── js/app.js
│   ├── fonts/
│   ├── icons/
│   └── manifest.webmanifest
├── appsettings.json
├── Dockerfile
├── docker-compose.yml
└── Program.cs
```

---

## 🗃 Model danych

| Encja | Przeznaczenie |
|---|---|
| `Category` | Kategorie produktów i zakupów (nazwa, kolor, kolejność) |
| `Ingredient` | Produkt w spiżarni: nazwa, ilość, jednostka, lokalizacja, daty, notatki |
| `ShoppingListItem` | Pozycja listy zakupów z ilością, jednostką i statusem kupienia |
| `IngredientAlias` | Własne dopasowanie polskiej nazwy do składnika TheMealDB |
| `RecipeCacheEntry` | Cache odpowiedzi TheMealDB (klucz, JSON, data zapisu) |
| `AppSetting` | Ustawienia aplikacji, m.in. zaszyfrowany klucz Groq |
| `ApplicationUser` | Konto ASP.NET Identity |

Lokalizacje przechowywania: `Pantry` (spiżarnia), `Fridge` (lodówka), `Freezer` (zamrażarka).

---

## 🛠 Rozwój projektu

### Migracje

Migracje są stosowane automatycznie przy starcie. Nową migrację utwórz po zmianie modeli:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add NazwaMigracji
```

### Przydatne endpointy

| Endpoint | Opis |
|---|---|
| `/` | Spiżarnia |
| `/zakupy` | Lista zakupów |
| `/przepisy` | Wyszukiwanie przepisów |
| `/ustawienia` | Ustawienia i kopie zapasowe |
| `/ustawienia/mapowanie` | Edytor dopasowań składników |
| `/konto` | Konto i domownicy |
| `/health` | Health check |
| `/api/backup` | Eksport JSON (wymaga logowania) |

### Checklist przed wdrożeniem

- [ ] `dotnet build` bez błędów
- [ ] `/health` zwraca `200`
- [ ] logowanie i rejestracja działają
- [ ] dodanie, edycja i usunięcie produktu
- [ ] przeniesienie zakupu do spiżarni
- [ ] wyszukiwanie przepisów i dodanie braków do zakupów
- [ ] eksport i import kopii JSON
- [ ] instalacja PWA na telefonie
- [ ] kopia `Data/pantry.db` i `App_Data/keys`

---

## ⚠️ Znane uwagi

- `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 (zależność tranzytywna EF Core) ma ostrzeżenie bezpieczeństwa `NU1903`. Należy zaktualizować pakiet, gdy pojawi się poprawiona wersja zgodna z EF Core 10.
- Aplikacja wymaga połączenia z serwerem — Blazor Server nie działa w pełni offline. Manifest PWA umożliwia instalację i wygodne uruchamianie, ale nie zastępuje trybu offline.
- TheMealDB jest darmowym API społecznościowym; dostępność i limity mogą się zmieniać.

---

## 📄 Licencja

Projekt prywatny / domowy. Brak licencji open source — wszelkie prawa zastrzeżone.
