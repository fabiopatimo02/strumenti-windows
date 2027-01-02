<div align="center">

# 🚦 Semaforo per Windows

**Vedi a colpo d'occhio cosa fa Claude Code: sta lavorando, ha finito o aspetta te.**
Un semaforo accanto all'orologio, riquadri dal vivo sulla scrivania, avvisi e storico.

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![Versione](https://img.shields.io/badge/versione-1.2-0D8C9E)
![Licenza](https://img.shields.io/badge/licenza-MIT-lightgrey)

<img src="immagini/dashboard.png" alt="I riquadri sulla scrivania" width="100%">

</div>

È la versione per Windows di [Semaforo Claude](https://github.com/fabiopatimo02/semaforo-claude) e [Riquadri](https://github.com/fabiopatimo02/riquadri), che sono per Mac. Qui è tutto in un solo programma.

---

## 📦 Installazione

1. Scarica **Semaforo.exe** dall'[ultima versione](https://github.com/fabiopatimo02/strumenti-windows/releases/latest).
2. Aprilo. Se Windows dice che l'app non è riconosciuta, premi **Ulteriori informazioni** e poi **Esegui comunque**: il programma non ha una firma a pagamento.
3. Premi **Collega** nell'avviso in basso a destra. Il programma si copia in `%LOCALAPPDATA%\Programs\Semaforo` e aggiunge i suoi segnali alle impostazioni di Claude Code, dopo averne salvato una copia.
4. Riavvia le chat già aperte. Quelle nuove si vedono subito.

**Serve:** Windows 10 o 11 e Claude Code. Il necessario (.NET Framework 4.8) c'è già in Windows 11 e nelle versioni aggiornate di Windows 10.

**Aggiornarlo:** scarica il nuovo **Semaforo.exe** e aprilo. Prende da solo il posto di quello vecchio, e le tue preferenze restano.

**Toglierlo:** tasto destro sul semaforo › Impostazioni › togli la spunta a **Collegato a Claude Code** e a **Apri all'accensione del PC**, poi **Chiudi**. Infine cancella la cartella `%LOCALAPPDATA%\Programs\Semaforo`.

---

## 🚦 Le luci

| Luce | Cosa vuol dire |
|---|---|
| ⚪ Bianca che sale | Sta lavorando |
| 🟡 Gialla che lampeggia | Ti chiede un permesso o una risposta |
| 🔴 Rossa che lampeggia | Le serve il PC |
| 🟢 Verde fissa | Ha finito, tocca a te. Si spegne quando apri la chat |
| 🔵 Azzurra fissa | Puoi scriverle, ma un'operazione continua in background |
| 🟡 🔴 Fisse | Crediti finiti (gialla) o ferma per un errore (rossa) |

---

## ✨ Cosa c'è

- **Accanto all'orologio:** semaforo, passo, percentuale e quanto manca. Si vede solo se c'è qualcosa in corso, mai sopra un gioco o un video a tutto schermo.
- **Dashboard:** titolo della chat, impegno, step con le sottobarre, quanto manca in totale e a che ora finisce, strumenti in uso, contesto. Tasto **Rispondi** quando Claude aspetta te.
- **Più chat insieme:** nella dashboard grande prendono il posto degli step, nella media si alternano ogni 5 secondi.
- **Altri riquadri:** Sessioni, Storico, Risorse del PC, Internet, Batteria (gialla col risparmio energetico). Ognuno in tre misure.
- **Stop a fine sessione:** il PC va in stop quando Claude ha finito. Vale una volta sola, aspetta gli altri lavori e un minuto prima ti avvisa.
- **Monitoraggio:** quando Claude tiene d'occhio batteria, processore, memoria o dischi compare l'icona del battito. Nei riquadri e nel menu si legge che cosa sta monitorando.
- **Download:** quando un'operazione di Claude scarica da Internet compare un foglio arancione con la freccia. Vale per quelle che si chiamano "Scarico…" o "Download…".
- **Guardia:** avvisa se un'operazione lunga non dà segni da più di 5 minuti.
- **Punto salvato:** quando il contesto sta per finire, Claude scrive dov'è arrivato in `.claude\punti` e lo rilegge dopo il riassunto.
- **Avvisi con suoni diversi** per finito, permesso, errore e punto salvato.

<img src="immagini/sessioni.png" alt="Più sessioni attive" width="80%">

<img src="immagini/operazioni.png" alt="Le icone di monitoraggio e del download, nei riquadri e nella barra" width="100%">

<img src="immagini/altri.png" alt="Sessioni, Storico, Risorse, Internet e Batteria" width="100%">

<img src="immagini/avvisi.png" alt="Il semaforo nella barra e gli avvisi" width="45%">

**Storico delle operazioni**, con filtri per stato, data, ora, durata e sessione:

<img src="immagini/storico.png" alt="La finestra dello storico" width="80%">

I dati nelle immagini sono d'esempio.

---

## 👆 Come si usa

- **Clic** sul semaforo: apre la chat. **Tasto destro**: menu con tutto.
- **Spostare un riquadro:** trascinalo. **Tasto destro** sul riquadro: Piccola, Media, Grande o togli.
- **Avanzamento preciso dei comandi lunghi:** fai stampare al comando righe così.

```bash
echo "AVANZAMENTO $i/$n clip · $nome"      # oppure: AVANZAMENTO 45%
```

---

## ⚠️ Cosa manca rispetto al Mac

- Crediti rimasti, pausa di una chat, pulizia dei dati temporanei, ricerca nelle sessioni.
- Temperature del PC e dati dell'hotspot dell'iPhone.
- Export di Final Cut Pro, che esiste solo su Mac, e la copia delle schede.

**Cosa è stato provato:** a ogni modifica il programma viene compilato e provato in automatico su un PC con Windows Server 2022 (la stessa base di Windows 10), compresi installazione, segnali, scrivania e avvisi. **Non ancora provati su un PC vero:** riquadro della batteria, Windows 11 e apertura delle chat nell'app Claude. Se qualcosa non va, [scrivilo qui](https://github.com/fabiopatimo02/strumenti-windows/issues).

---

## ⚙️ Come funziona

Claude Code avvisa il programma a ogni azione con i suoi [hook](https://code.claude.com/docs/en/hooks), in meno di un decimo di secondo. I dati restano sul PC: niente viene mandato su Internet.

- **Consumi misurati** sul PC di prova: circa 2,5% di un core con una chat in corso, 90 MB di memoria.
- **Riquadri coperti** da una finestra a tutto schermo: non si disegnano.
- **Luci:** scattano circa due volte al secondo. Stanno ferme se in Windows sono spenti gli effetti di animazione.

| File | Cosa fa |
|---|---|
| [`Ricevitore.cs`](Ricevitore.cs) | Riceve i segnali di Claude Code e salva il punto |
| [`Dati.cs`](Dati.cs) | Chat, step, tempi, operazioni e storico |
| [`App.cs`](App.cs) | Preferenze, app Claude e chat già viste |
| [`Riquadri.cs`](Riquadri.cs), [`Grafica.cs`](Grafica.cs) | I riquadri |
| [`Striscia.cs`](Striscia.cs) | Il semaforo accanto all'orologio |
| [`Riposo.cs`](Riposo.cs) | Stop a fine sessione, avvisi e suoni |
| [`Storico.cs`](Storico.cs) | La finestra dello storico |
| [`Letture.cs`](Letture.cs) | Processore, memoria, disco, rete e batteria |
| [`Programma.cs`](Programma.cs) | Avvio, menu e installazione |
| [`Prove.cs`](Prove.cs) | Le prove automatiche |

**Compilarlo da solo:** `dotnet build -c Release -o uscita`

---

## 🆕 Novità

| Versione | Data | Cosa è arrivato |
|---|---|---|
| **1.2** | 02/01/2027 | **Icona del download** nella barra e nei riquadri, quando un'operazione di Claude scarica da Internet |
| **1.1** | 01/01/2027 | **Icona di monitoraggio** nella barra e nei riquadri, con scritto che cosa Claude sta monitorando, anche nel menu |
| **1.0.1** | 31/12/2026 | La barra del riquadro Batteria diventa **gialla col risparmio energetico**. Per **aggiornare** basta aprire il file nuovo |
| **1.0** | 30/12/2026 | Prima versione |

## 📄 Licenza

[MIT](LICENSE)
