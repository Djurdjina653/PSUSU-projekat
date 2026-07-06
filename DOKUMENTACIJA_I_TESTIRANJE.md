# SCADA Aplikacija — Detaljno objašnjenje koda i uputstvo za testiranje

Ovaj dokument objašnjava svaki fajl i svaku funkciju u rešenju, i daje korak-po-korak
uputstvo kako da se proveri da li su sve tražene funkcionalnosti iz projektnog zadatka
zaista ispunjene.

Rešenje se sastoji od tri projekta:

- **PLCSimulator** — simulira fizički PLC uređaj (izvor vrednosti).
- **DataConcentrator** — model podataka, baza (Entity Framework), skeniranje, alarmi, logovanje.
- **ScadaGUI** — WPF grafički interfejs (jedini projekat koji korisnik direktno vidi).

---

## 1. PLCSimulator projekat

### `PLCSimulatorManager.cs`

Simulira PLC uređaj — izvor "sirovih" vrednosti na fiksnim adresama (ADDR001-ADDR016).

| Adrese | Značenje |
|---|---|
| ADDR001-ADDR004 | 4 analogna ulaza (AI) |
| ADDR005-ADDR008 | 4 analogna izlaza (AO) |
| ADDR009, ADDR011-ADDR013 | 4 digitalna ulaza (DI) |
| ADDR010, ADDR014-ADDR016 | 4 digitalna izlaza (DO) |

**Polja:**
- `addressValues` — rečnik adresa i njihovih trenutnih (double) vrednosti.
- `locker` — objekat za `lock`, obezbeđuje da čitanje/pisanje iz više niti odjednom ne izazove race condition (**ovo je eksplicitno traženo u zadatku**).
- `running` — kooperativna zastavica za bezbedno gašenje pozadinskih niti (bez `Thread.Abort()`, koji može da izazove zamrzavanje aplikacije pri gašenju).

**Funkcije:**
- `PLCSimulatorManager()` (konstruktor) — inicijalizuje sve adrese na 0.
- `StartPLCSimulator()` — pokreće dve pozadinske niti: `GeneratingAnalogInputs` i `GeneratingDigitalInputs`.
- `GeneratingAnalogInputs()` — svakih 100ms generiše nove vrednosti za 4 AI adrese (sinus, rampa, kosinus, random) — ovo simulira "žive" senzore.
- `GeneratingDigitalInputs()` — svake sekunde invertuje (0↔1) vrednosti 4 DI adrese — simulira digitalne senzore koji se pale/gase.
- `GetAnalogValue(address)` — vraća trenutnu vrednost sa date adrese (**zaključano** preko `lock(locker)`).
- `SetAnalogValue(address, value)` / `SetDigitalValue(address, value)` — upisuje vrednost na adresu (**zaključano**) — koristi se kada GUI upisuje u AO/DO.
- `RandomNumberBetween(min, max)` — pomoćna funkcija za generisanje slučajnog broja.
- `Abort()` — kooperativno zaustavlja obe pozadinske niti (postavlja `running = false`, niti same izađu iz `while` petlje).

---

## 2. DataConcentrator projekat

### 2.1. `Model` folder — tagovi

**`TagType.cs`** — enumeracija `{ DI, DO, AI, AO }`, koristi se kao diskriminator u bazi i za prikaz tipa u tabeli.

**`IInputTag.cs`, `IOutputTag.cs`, `IAnalogTag.cs`** — interfejsi (ugovori) koji grupišu zajedničke osobine:
- `IInputTag`: `ScanTime`, `OnScan` (imaju ih AI i DI).
- `IOutputTag`: `InitialValue` (imaju ih AO i DO).
- `IAnalogTag`: `LowLimit`, `HighLimit`, `Units` (imaju ih AI i AO).

Ovi interfejsi omogućavaju da `DataConcentratorManager` piše generički kod (npr. "za bilo koji `IInputTag` pokreni skeniranje") bez obzira da li je u pitanju AI ili DI.

**`Tag.cs`** — apstraktna bazna klasa za sve tagove:
- `Name` (`[Key]`, jedinstveni identifikator/primarni ključ u bazi), `Description`, `IOAddress`.
- `Value` — trenutna vrednost (nije mapirana u bazu — `[NotMapped]` — jer se non-stop menja skeniranjem).
- `LastUpdate` — vreme poslednje promene vrednosti.
- `Type` — apstraktno svojstvo, svaka izvedena klasa vraća svoj `TagType`.
- Implementira `INotifyPropertyChanged` (`OnPropertyChanged`) da bi WPF tabela automatski osvežavala prikaz kad se vrednost promeni.

**`AnalogInput.cs`, `AnalogOutput.cs`, `DigitalInput.cs`, `DigitalOutput.cs`** — nasleđuju `Tag`, svaka dodaje samo svoje specifične osobine (tačno prema tabeli iz zadatka: scan time/on-off scan samo za ulaze, low/high limit/units samo za analogne, deadband/hysteresis samo za AI, initial value samo za izlaze). `AnalogInput` dodatno ima:
- `Alarms` — listu alarma vezanih za taj ulaz (navigation property).
- `AlarmIndicator` — računsko svojstvo koje vraća `Active` ako postoji makar jedan aktivan alarm, `Acknowledged` ako nijedan nije aktivan ali postoji potvrđen, inače `Inactive`. **Ovo pokreće crveno/žuto bojenje reda u glavnoj tabeli.**

### 2.2. Alarmi

**`Alarm.cs`** — sadrži i dve enumeracije:
- `AlarmDirection { Above, Below }` — da li se alarm javlja kad vrednost pređe iznad ili ispod granice.
- `AlarmState { Inactive, Active, Acknowledged }` — trenutno stanje alarma.
- Klasa `Alarm`: `Id`, `AnalogInputName` (strani ključ ka AI tagu), `LimitValue`, `Direction`, `Message`, `State`.

**`ActivatedAlarm.cs`** — zapis "istorije" alarma koji su se zaista desili: `Id`, `AlarmId`, `TagName`, `Message`, `Time`. Ovo je treća tražena tabela ("aktivirani alarmi").

**`TagValueHistory.cs`** — dodatna (4.) tabela koju sam uveo da bi radili **Report** dugme i **Filter** prozor — čuva svaku očitanu vrednost svakog tagova sa vremenskom oznakom (`TagName`, `Value`, `Time`).

### 2.3. `ContextClass.cs`

Entity Framework `DbContext` (singleton — `ContextClass.Instance`).
- `Tags`, `Alarms`, `ActivatedAlarms`, `TagValueHistory` — 4 `DbSet` (4 tabele u bazi).
- `OnModelCreating()` — konfiguriše **Table-per-Hierarchy** mapiranje: `AnalogInput`/`AnalogOutput`/`DigitalInput`/`DigitalOutput` se čuvaju u JEDNOJ tabeli `Tags`, a razlikuju se preko skrivene kolone `TagType` ("AI"/"AO"/"DI"/"DO").

### 2.4. `Logger.cs`

- `TraceFlags` — `[Flags]` enumeracija bitova (TagAdd, TagRemove, AlarmAdd, Alarm, Write, ScanToggle, Report, Filter, ImportExport, Error, itd.). Svaki checkbox u GUI-ju odgovara jednoj ili više ovih vrednosti.
- `Logger.TraceWord` — trenutno aktivna kombinacija bitova (koje kategorije se zapravo upisuju u log).
- `Logger.Log(category, message)` — proverava da li je `category` uključena u `TraceWord`; ako jeste, dopisuje red u `system.log` (sa `[datum vreme] [kategorija] poruka`). Fajl se nalazi pored `.exe` fajla (`bin\Debug`).

### 2.5. `ConfigService.cs`

- `TagDto` — "ravna" (flat) klasa koja opisuje bilo koji tag (svi mogući atributi u jednoj strukturi) — pogodna za JSON.
- `Export(path, tags)` — pretvara listu tagova u listu `TagDto` objekata i upisuje ih kao JSON u fajl (koristi ugrađeni `DataContractJsonSerializer`, ne zahteva dodatne NuGet pakete).
- `Import(path)` — čita JSON fajl i pretvara ga nazad u listu pravih `Tag` objekata (`AnalogInput`/`AnalogOutput`/`DigitalInput`/`DigitalOutput`, zavisno od `TagType` polja).
- `ToDto(tag)` / `FromDto(dto)` — privatne pomoćne funkcije koje rade konverziju u oba smera.

### 2.6. `DataConcentratorManager.cs` — centralna komponenta

Ovo je "mozak" Data Concentrator-a. Statička je klasa (postoji samo jedna instanca u celoj aplikaciji) i namerno **ne zavisi ni od jedne WPF biblioteke** — GUI se pretplaćuje na njene evente i sam radi thread-marshaling.

**Događaji (evente) koje GUI sluša:**
- `TagValueUpdated(tag, value)` — nova vrednost pročitana za tag.
- `AlarmActivated(alarm)` — alarm se upravo aktivirao.
- `TagAlarmStateChanged(tag)` — treba osvežiti boju reda za dati AI tag.

**Funkcije:**
- `Initialize()` — poziva se pri pokretanju aplikacije: učitava sve tagove/alarme/aktivirane alarme iz baze, pokreće PLC simulator, i pokreće skeniranje za sve tagove koji imaju `OnScan = true`.
- `Shutdown()` — poziva se pri zatvaranju glavnog prozora: **kooperativno** (bez `Thread.Abort()`) gasi sve niti za skeniranje, gasi PLC simulator, snima poslednje izmene u bazu.
- `AddTag(tag)` — dodaje tag u bazu, loguje, i ako je ulazni tag sa uključenim skeniranjem — pokreće ga.
- `RemoveTag(tag)` — zaustavlja skeniranje, briše sve alarme vezane za taj tag (ako je AI), briše tag iz baze.
- `WriteToTag(tag, value)` — upisuje vrednost u PLC (samo za AO/DO) i osvežava `tag.Value`.
- `ToggleScan(tag, on)` — uključuje/isključuje skeniranje za ulazni tag (**dugme "Start/Stop scan"**).
- `AddAlarm(alarm)` / `RemoveAlarm(alarm)` — dodaju/uklanjaju alarm iz baze.
- `AcknowledgeAlarm(alarm)` — menja stanje alarma iz `Active` u `Acknowledged` (samo ako je trenutno aktivan).
- `StartScan(tag)` / `StopScan(tag)` — interno pokreću/zaustavljaju pozadinsku nit za dati tag (koriste `PLC.tagThreads` rečnik).
- `ScanLoop(tag)` — telo pozadinske niti: čita vrednost sa PLC-a, upisuje je u istoriju (`TagValueHistory`), obaveštava GUI (`TagValueUpdated`), proverava alarme (ako je AI), i spava `ScanTime` milisekundi pre sledećeg ciklusa.
- `CheckAlarms(ai, value)` — za svaki alarm vezan za dati AI proverava da li je vrednost prešla granicu (+ histerezis); ako jeste i alarm još nije aktivan — aktivira ga, upisuje `ActivatedAlarm` u bazu, loguje, i obaveštava GUI.
- `GenerateReport(path)` — **osnovna funkcionalnost** — za svaki AI tag pronalazi sve istorijske vrednosti koje su bile u opsegu `(HighLimit+LowLimit)/2 ± 5` i upisuje ih u .txt fajl.
- `GenerateFilteredReport(...)` — **dodatna funkcionalnost (filtriranje)** — isto kao gore, ali sa proizvoljnim (opcionim) filterima: ime taga, vremenski opseg, vrednosni opseg.

### 2.7. `PLC.cs`

Singleton omotač (`PLC.Instance`) oko `PLCSimulatorManager` — lenjo (lazy) kreira i pokreće simulator čim mu se prvi put pristupi. `PLC.tagThreads` — rečnik `ime_taga → nit` koji koristi `DataConcentratorManager` da prati koje niti trenutno rade.

---

## 3. ScadaGUI projekat

### `App.xaml` / `App.xaml.cs`

Ulazna tačka aplikacije.
- `OnStartup()` — registruje globalni hvatač grešaka (da aplikacija ne "puca" bez traga), zatim **pre** pokretanja skeniranja poziva `BindingOperations.EnableCollectionSynchronization(...)` za sve tri kolekcije (Tags/Alarms/ActivatedAlarms) — ovo je ono što omogućava da pozadinske niti bezbedno dodaju/uklanjaju stavke iz kolekcija koje su prikazane u tabelama, bez pucanja WPF-a. Zatim poziva `DataConcentratorManager.Initialize()`.
- `App_DispatcherUnhandledException` / `CurrentDomain_UnhandledException` — hvataju neočekivane greške, loguju ih i prikazuju poruku umesto da aplikacija "pukne" bez objašnjenja.

### `MainWindow.xaml` / `MainWindow.xaml.cs` — glavni prozor

- **Tabela tagova** (`TagsGrid`) — prikazuje sve tagove (Name, Type, Description, IOAddress, Value, OnScan, ScanTime, LowLimit, HighLimit, Units). Boja reda: **crvena ako je AI u stanju `Active` alarma, žuta ako je `Acknowledged`** (`DataTrigger` na `AlarmIndicator`).
- **Dugmad na vrhu:**
  - `Add tag / alarm` → otvara `AddWindow`.
  - `Remove tag` → briše selektovani tag (uz potvrdu).
  - `Details` → otvara `AlarmDetailsWindow` za selektovani AI.
  - `Start/Stop scan` → poziva `ToggleScan` za selektovani ulazni tag.
  - `Report` → poziva `GenerateReport` i traži gde da sačuva .txt.
  - `Filter` → otvara `FilterWindow`.
  - `Export config` / `Import config` → pozivaju `ConfigService.Export`/`Import`.
- **Write value** — tekstualno polje + dugme `Write`, upisuje vrednost u selektovani izlazni tag (AO/DO), sa validacijom (DO prihvata samo 0/1).
- **Trace bitovi** — 7 checkbox-ova; svaki uključuje/isključuje jednu ili više `TraceFlags` kategorija; `Logger.TraceWord` se ažurira odmah, a pored checkbox-ova se ispisuje trenutna numerička vrednost ("Traceword: 1234").
- **Activated alarms** — donja tabela, prikazuje sve zabeležene aktivacije alarma (živo se ažurira jer je vezana za `ContextClass.Instance.ActivatedAlarms.Local`).
- `Window_Closing` — poziva `DataConcentratorManager.Shutdown()`.

### `AddWindow.xaml` / `AddWindow.xaml.cs`

Jedan prozor za dodavanje **i** tagova **i** alarma — combo box na vrhu (`AI/AO/DI/DO/Alarm`) menja koji su paneli vidljivi (`UpdatePanels()`). Validacija (`AddTag`, `SetInputProps`, `SetAnalogProps`, `ParseDouble`) sprečava npr. unos slova umesto broja, prazno ime, dupli naziv taga, `HighLimit <= LowLimit`, itd. — baca `Exception` sa jasnom porukom koja se prikazuje u `MessageBox`. `AddAlarm()` — kreira `Alarm` vezan za odabrani AI.

### `AlarmDetailsWindow.xaml` / `.cs`

Otvara se na "Details" dugme za selektovani AI — prikazuje sve alarme tog taga u tabeli sa kolonama Limit/Direction/Message/State. Dugmad `Acknowledge` i `Remove` pozivaju odgovarajuće metode iz `DataConcentratorManager` i osvežavaju `AlarmIndicator` (boju reda) u glavnoj tabeli.

### `FilterWindow.xaml` / `.cs`

Dodatna funkcionalnost — combo box sa imenima AI tagova, dva `DatePicker`-a (od/do), dva tekstualna polja (vrednost od/do) — sva polja opciona. Dugme `Generate TXT` poziva `DataConcentratorManager.GenerateFilteredReport(...)`.

---

## 4. Uputstvo za testiranje svih traženih funkcionalnosti

> Pre testiranja: pokrenite aplikaciju (F5). Baza `ScadaDb` će se automatski kreirati
> (prazna — nema tagova) pri prvom pokretanju. Prvo dodajte par tagova kako je opisano ispod.

### 4.1. Dodavanje analognih i digitalnih tagova (AI/AO/DI/DO)

1. Klik na **Add tag / alarm**.
2. U combo box-u izaberite **AI**. Popunite: Name = `AI1`, Description = bilo šta, I/O address = `ADDR001`, Scan time = `1000`, čekirajte On scan, Low limit = `0`, High limit = `100`, Units = `°C`, Deadband = `0`, Hysteresis = `2`. Kliknite **Confirm**.
3. Ponovite za **AO** (npr. Name=`AO1`, IOAddress=`ADDR005`, Low/High limit, Units, Initial value), **DI** (Name=`DI1`, IOAddress=`ADDR009`, Scan time, On scan), **DO** (Name=`DO1`, IOAddress=`ADDR010`, Initial value).

**Očekivano:** sva 4 taga se pojavljuju u tabeli, sa ispravnim koloni popunjenim samo tamo gde ima smisla (npr. `AO1` nema Scan time, `DI1` nema Low/High limit).

### 4.2. Validacija unosa

- Pokušajte da ostavite Name prazno → poruka o grešci, tag se ne dodaje.
- Pokušajte da unesete isti Name dva puta → poruka "Tag sa tim imenom već postoji".
- Za AI/AO unesite High limit manji od Low limit → poruka o grešci.
- Unesite slovo umesto broja u Scan time/Low limit/itd. → poruka "mora biti validan broj".
- Primetite da AddWindow **fizički ne prikazuje** polja koja ne pripadaju odabranom tipu (npr. birajući DO ne vidite Low/High limit/Units/Scan time) — ovo je onemogućavanje unosa neadekvatnih podataka.

### 4.3. Dodavanje/uklanjanje alarma nad AI

1. **Add tag / alarm** → tip **Alarm** → izaberite `AI1`, Limit value = `50`, Direction = `Above`, Message = `Previsoka temperatura`. Confirm.
2. Selektujte `AI1` u tabeli → **Details** → alarm se vidi u listi, State = `Inactive`.
3. Za brisanje: u istom prozoru selektujte alarm → **Remove**.

### 4.4. Signalizacija bojom (crveno/žuto)

1. Uključite skeniranje za `AI1` (selektujte ga → **Start/Stop scan**, ili ga odmah napravite sa čekiranim On scan).
2. Pošto `PLCSimulatorManager` generiše sinusoidu na ADDR001 (opseg -100..100), vrednost `AI1` će povremeno preći 50 → red za `AI1` postaje **crven**, a u tabeli **Activated alarms** se pojavljuje novi red.
3. Otvorite **Details** za `AI1` → **Acknowledge** → red postaje **žut**. Kada vrednost padne ispod granice, alarm se vraća u `Inactive` i boja nestaje.

### 4.5. Pisanje vrednosti u izlaz (AO/DO)

1. Selektujte `AO1` → u polje **Write value** unesite npr. `42` → **Write**.
2. Kolona Value za `AO1` treba odmah da se ažurira na `42.00`.
3. Za `DO1` pokušajte da upišete `5` → poruka o grešci ("samo 0 ili 1"); upišite `1` → prihvata se.

### 4.6. Uključivanje/isključivanje skeniranja (on/off scan)

1. Selektujte `AI1` ili `DI1` → **Start/Stop scan** — checkbox "On scan" u tabeli se menja, a vrednost taga se prestaje/počinje da menja.
2. Pokušajte to dugme na `AO1` (izlazni tag) → poruka da je to moguće samo za ulazne tagove.

### 4.7. Perzistencija u bazu (3+1 tabele)

1. Zatvorite i ponovo pokrenite aplikaciju.
2. Svi tagovi, alarmi i njihova stanja treba da su i dalje tu (učitani iz baze pri `Initialize()`).
3. (Opciono, za profesora) Otvorite bazu preko SQL Server Object Explorer-a u Visual Studiju — trebalo bi da vidite tabele `Tags`, `Alarms`, `ActivatedAlarms`, `TagValueHistory`.

### 4.8. system.log

1. Otvorite `bin\Debug\system.log` (u folderu `ScadaGUI\bin\Debug`) tekst editorom nakon što ste odradili par akcija (dodavanje taga, acknowledge, write, itd).
2. Trebalo bi da vidite redove oblika: `[2026-07-05 19:10:22] [TagAdd] Tag dodat: AI1 (AI)`.
3. Skinite čekiranje sa npr. "Write" checkbox-a u sekciji Trace bitovi, uradite Write na nekom tagu → red se **neće** pojaviti u log fajlu (jer ta kategorija nije uključena u traceword).

### 4.9. Report dugme (osnovna funkcionalnost)

1. Pustite `AI1` da skenira par minuta (sinusoida prolazi kroz `(100+0)/2=50 ± 5`, tj. 45-55, više puta u minuti).
2. Kliknite **Report**, sačuvajte `report.txt`.
3. Otvorite fajl — trebalo bi da vidite redove `AI1  <vreme>  <vrednost oko 50>` za svaki trenutak kad je vrednost bila u tom opsegu.

### 4.10. Dodatna funkcionalnost — Filtriranje podataka

1. Kliknite **Filter**.
2. Ostavite sva polja prazna → **Generate TXT** → treba da generiše fajl sa **svim** zabeleženim vrednostima svih tagova (nijedan uslov nije primenjen).
3. Izaberite `AI1` u combo box-u, i unesite vrednost od `40` do `60` → generisani fajl treba da sadrži samo redove `AI1` sa vrednošću u tom opsegu.
4. Probajte samo sa vremenskim opsegom (Vreme od = danas) → treba da filtrira samo današnje zapise.

### 4.11. Dodatna funkcionalnost — Trace bitovi za logove

1. U sekciji "Trace bitovi za system.log", štiklirajte/odštiklirajte razne checkbox-ove i posmatrajte kako se broj pored njih (`Traceword: X`) menja.
2. Isključite sve → broj postaje `0`, i nijedna nova akcija se više ne loguje u `system.log`.
3. Uključite samo "Error" → napravite grešku (npr. probajte import fajla koji ne postoji) → samo ta greška treba da se upiše u log, ostale akcije ne.

### 4.12. Dodatna funkcionalnost — Export/import konfiguracije

1. Kliknite **Export config**, sačuvajte `config.json`. Otvorite fajl tekst editorom — trebalo bi da vidite JSON niz sa svim tagovima i njihovim osobinama.
2. Obrišite jedan tag iz aplikacije (npr. `DO1`).
3. Kliknite **Import config**, izaberite isti `config.json` — `DO1` bi trebalo ponovo da se pojavi u tabeli (tagovi sa imenima koji već postoje se preskaču, da ne bi bilo duplikata).

---

## 5. Napomena o arhitekturi (thread-safety)

Sve pozadinske niti koje čitaju vrednosti (po jedna za svaki tag koji skenira) pristupaju
bazi i PLC simulatoru isključivo kroz `lock` (deljeni `CollectionLock`, odnosno `locker`
unutar `PLCSimulatorManager`), a WPF kolekcije se ažuriraju bezbedno preko
`BindingOperations.EnableCollectionSynchronization`. Niti se zaustavljaju **kooperativno**
(preko `OnScan = false`), a ne nasilno (`Thread.Abort()`), da ne bi došlo do zamrzavanja
aplikacije pri gašenju (ovo je bio uzrok problema sa "zaključanim DLL fajlom" koji ste
ranije prijavili).
