"use strict";

const MaximumEntries = 5000;
const TransportEvents = new Set(["2109", "3101", "3103", "ServiceCommunicationFailed", "CommunicationFailed",
    "ChannelChanged"]);
const BoardOperations = new Set(["ApplyMatchUpdate", "Validate"]);

function normalizeEntry(raw, filename) {
    if (!raw || typeof raw !== "object" || Array.isArray(raw)) {
        return null;
    }

    const properties = raw.Properties ?? raw.Payload ?? {};
    const event = properties.EventId ?? raw.EventId;
    const eventInfo = typeof event === "object" && event !== null ? event : { Id: event };
    const eventName = eventInfo.Name || raw.EventName || "";
    const id = String(eventInfo.Id ?? "");
    const timestamp = raw.Timestamp ?? raw.TimeStamp;
    const level = raw.Level;
    if (typeof timestamp !== "string" || typeof level !== "string") {
        return null;
    }

    const category = properties.EventCategory ?? "";
    const isClient = (raw.ProviderName ?? raw.EventSourceName) === "Vertigo-Client" || /^31\d\d$/.test(id);
    const operation = properties.operation ?? properties.Operation;
    let source = "Otro";
    if (category === "Security" || /^security-/i.test(filename)) {
        source = "Security";
    } else if (TransportEvents.has(id) || TransportEvents.has(eventName)) {
        source = "Transporte";
    } else if (isClient) {
        source = BoardOperations.has(operation) && (id === "3105" || eventName === "UnexpectedFailure")
            ? "Local" : "Cliente";
    } else if (category === "Technical" || /^technical-/i.test(filename)) {
        source = "Technical";
    }

    return {
        source, level, timestamp, sortTime: Date.parse(timestamp) || 0,
        event: [id, eventName].filter(Boolean).join(" "),
        message: raw.RenderedMessage ?? raw.Message ?? raw.MessageTemplate ?? operation ?? eventName,
        correlation: properties.CorrelationId ?? properties.ConnectionId ?? raw.ActivityId ?? "",
        detail: JSON.stringify(raw, null, 2),
    };
}

function readEntries(text, filename) {
    const entries = [];
    let unreadable = 0;
    for (const line of text.split(/\r?\n/)) {
        if (!line.trim()) {
            continue;
        }

        try {
            const entry = normalizeEntry(JSON.parse(line), filename);
            if (entry) {
                entries.push(entry);
            } else {
                unreadable++;
            }
        } catch (error) {
            if (!(error instanceof SyntaxError)) {
                throw error;
            }

            unreadable++;
        }
    }

    return { entries, unreadable };
}

function startViewer() {
    const files = document.querySelector("#files");
    const source = document.querySelector("#source");
    const level = document.querySelector("#level");
    const query = document.querySelector("#query");
    const status = document.querySelector("#status");
    const rows = document.querySelector("#events");
    const template = document.querySelector("#row");

    let entries = [];
    let skipped = 0;
    let total = 0;
    let unreadableFiles = 0;
    let generation = 0;

    function render() {
        const needle = query.value.trim().toLowerCase();
        const filtered = entries.filter(entry =>
            (!source.value || entry.source === source.value)
            && (!level.value || entry.level === level.value)
            && [entry.event, entry.message, entry.correlation].some(value =>
                String(value).toLowerCase().includes(needle)));
        const fragment = document.createDocumentFragment();
        for (const entry of filtered) {
            const row = template.content.cloneNode(true);
            const cells = row.querySelectorAll("td");
            [entry.timestamp, entry.source, entry.level, entry.event].forEach((value, index) => {
                cells[index].textContent = value;
            });
            row.querySelector("summary").textContent = entry.message || "Ver propiedades";
            row.querySelector("pre").textContent = entry.detail;
            fragment.append(row);
        }

        rows.replaceChildren(fragment);
        status.textContent = `${filtered.length} coincidencias entre ${entries.length} eventos recientes. `
            + `${total} eventos leídos, ${skipped} líneas omitidas y ${unreadableFiles} archivos inaccesibles.`;
    }

    files.addEventListener("change", async () => {
        const current = ++generation;
        let newest = [];
        let invalid = 0;
        let count = 0;
        let failed = 0;
        status.textContent = "Leyendo archivos…";
        for (const file of files.files) {
            try {
                const result = readEntries(await file.text(), file.name);
                count += result.entries.length;
                invalid += result.unreadable;
                newest = newest.concat(result.entries)
                    .sort((left, right) => right.sortTime - left.sortTime).slice(0, MaximumEntries);
            } catch {
                failed++;
            }

            if (generation !== current) {
                return;
            }
        }

        entries = newest;
        skipped = invalid;
        total = count;
        unreadableFiles = failed;
        const levels = [...new Set(entries.map(entry => entry.level))].sort();
        level.replaceChildren(new Option("Todos", ""), ...levels.map(value => new Option(value, value)));
        render();
    });

    source.addEventListener("change", render);
    level.addEventListener("change", render);
    query.addEventListener("input", render);
}

if (typeof document !== "undefined") {
    startViewer();
}
if (typeof module !== "undefined") {
    module.exports = { readEntries };
}
