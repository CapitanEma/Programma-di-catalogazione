// Aggiorna i risultati mentre si scrive. Senza JavaScript la ricerca funziona con il pulsante "Cerca".
import "./images.js";

const form = document.getElementById("search");
const input = form.elements.q;
const results = document.getElementById("results");
const pause = 300;

let timer;
let request;
let shown = input.value.trim();

async function search() {
    clearTimeout(timer);
    const query = input.value.trim();
    if (query === shown) {
        return;
    }

    shown = query;
    request?.abort();
    request = new AbortController();
    const { signal } = request;
    const parameters = query ? `?${new URLSearchParams({ q: query })}` : "";
    try {
        const response = await fetch(form.dataset.resultsUrl + parameters, {
            headers: { "X-Requested-With": "XMLHttpRequest" },
            signal,
        });
        if (response.status === 401) {
            // La sessione è scaduta: la pagina completa porta al login e poi torna alla ricerca.
            location.assign(form.action + parameters);
            return;
        }

        if (!response.ok) {
            throw new Error(`Errore ${response.status}`);
        }

        const html = await response.text();
        if (!signal.aborted) {
            results.innerHTML = html;
            // Tornando indietro da una carta si ritrova la stessa ricerca.
            history.replaceState(null, "", form.action + parameters);
        }
    } catch {
        if (!signal.aborted) {
            shown = null;
            const message = document.createElement("p");
            message.className = "alert alert-danger";
            message.textContent = "La ricerca non è riuscita. Controlla il collegamento al server e riprova.";
            results.replaceChildren(message);
        }
    }
}

function searchSoon(event) {
    clearTimeout(timer);
    // Durante la scrittura in giapponese il testo è provvisorio finché non si conferma.
    if (!event.isComposing) {
        timer = setTimeout(search, pause);
    }
}

input.addEventListener("input", searchSoon);
input.addEventListener("compositionend", () => {
    clearTimeout(timer);
    timer = setTimeout(search, pause);
});
form.addEventListener("submit", (event) => {
    event.preventDefault();
    search();
});
