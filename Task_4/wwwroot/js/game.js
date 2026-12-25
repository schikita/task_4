import { verifyRoundProof } from "./hmac-verify.js";
import { initDragMoves } from "./drag-moves.js";

const DEFAULT_MOVES = ["Rock", "Paper", "Scissors"];
const FALLBACK_POOL = [
    "Osiris", "Fire", "Borg", "Frost", "Volt", "Hydra", "Chronos",
    "Nova", "Eclipse", "Titan", "Mirage", "Venom", "Aether", "Golem"
];

const state = {
    moves: loadMoves(),
    currentRound: null,     // ответ /api/round/start
    lastPlayResult: null,   // ответ /api/round/play
    busy: false
};

const els = {
    roundStatus: document.getElementById("round-status"),
    roundId: document.getElementById("round-id"),
    roundNonce: document.getElementById("round-nonce"),
    roundMovesHash: document.getElementById("round-moves-hash"),
    roundHmac: document.getElementById("round-hmac"),
    movesBoard: document.getElementById("moves-board"),
    outcomeBanner: document.getElementById("outcome-banner"),
    proofDetails: document.getElementById("proof-details"),
    playerMove: document.getElementById("player-move"),
    computerMove: document.getElementById("computer-move"),
    proofSecret: document.getElementById("proof-secret"),
    proofMovesMatch: document.getElementById("proof-moves-match"),
    proofHmacValid: document.getElementById("proof-hmac-valid"),
    btnNewRound: document.getElementById("btn-new-round"),
    btnVerifyProof: document.getElementById("btn-verify-proof"),
    btnTamperTest: document.getElementById("btn-tamper-test"),
    btnToggleSettings: document.getElementById("btn-toggle-settings"),
    settingsPanel: document.getElementById("settings-panel"),
    movesSortable: document.getElementById("moves-sortable"),
    btnAddPair: document.getElementById("btn-add-pair"),
    btnRemovePair: document.getElementById("btn-remove-pair"),
    btnResetMoves: document.getElementById("btn-reset-moves"),
    newMoveInput: document.getElementById("new-move-input"),
    btnAddCustomMove: document.getElementById("btn-add-custom-move"),
    settingsError: document.getElementById("settings-error"),
    assistantQuestion: document.getElementById("assistant-question"),
    btnAskAssistant: document.getElementById("btn-ask-assistant"),
    assistantMeta: document.getElementById("assistant-meta"),
    assistantAnswer: document.getElementById("assistant-answer")
};

const dragController = els.movesSortable
    ? initDragMoves(
        els.movesSortable,
        () => state.moves,
        async (nextMoves, action, removedIndex) => {
            if (els.settingsError) els.settingsError.textContent = "";

            if (action === "remove") {
                const filtered = nextMoves.filter((_, idx) => idx !== removedIndex);
                if (filtered.length < 3 || filtered.length % 2 === 0) {
                    if (els.settingsError) {
                        els.settingsError.textContent = "Для сохранения нечётного N >= 3 используйте кнопки +2 / -2 хода.";
                    }
                    dragController.render();
                    return;
                }
                state.moves = filtered;
            } else {
                state.moves = nextMoves;
            }

            saveMoves(state.moves);
            renderMovesBoard();
            dragController.render();
            await startRound();
        }
    )
    : null;

function loadMoves() {
    try {
        const raw = localStorage.getItem("rps_hmac_moves");
        const parsed = raw ? JSON.parse(raw) : null;
        if (Array.isArray(parsed) && parsed.length >= 3 && parsed.length % 2 === 1) {
            return parsed;
        }
    } catch { /* ignore */ }
    return [...DEFAULT_MOVES];
}

function saveMoves(moves) {
    try {
        localStorage.setItem("rps_hmac_moves", JSON.stringify(moves));
    } catch { /* ignore */ }
}

function pickUniqueName(existing) {
    const used = new Set(existing.map((m) => m.trim().toLowerCase()));
    for (const candidate of FALLBACK_POOL) {
        if (!used.has(candidate.toLowerCase())) return candidate;
    }
    let i = 2;
    while (used.has(`Move ${i}`)) i++;
    return `Move ${i}`;
}

function renderMovesBoard() {
    if (!els.movesBoard) return;
    els.movesBoard.innerHTML = "";
    state.moves.forEach((move, index) => {
        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "btn btn-outline-dark px-3 py-2";
        btn.textContent = move;
        btn.disabled = state.busy || !state.currentRound || Boolean(state.lastPlayResult);
        btn.addEventListener("click", () => playRound(index));
        els.movesBoard.appendChild(btn);
    });
}

async function startRound() {
    state.busy = true;
    state.lastPlayResult = null;
    if (els.btnVerifyProof) els.btnVerifyProof.disabled = true;
    if (els.btnTamperTest) els.btnTamperTest.disabled = true;
    if (els.proofDetails) els.proofDetails.classList.add("d-none");
    if (els.roundStatus) {
        els.roundStatus.className = "badge bg-info text-dark";
        els.roundStatus.textContent = "Создание коммита...";
    }
    renderMovesBoard();

    try {
        const res = await fetch("/api/round/start", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ moves: state.moves })
        });
        const data = await res.json();
        if (!res.ok) throw new Error(data.message || "Не удалось начать раунд");

        state.currentRound = data;
        if (els.roundId) els.roundId.textContent = data.roundId;
        if (els.roundNonce) els.roundNonce.textContent = data.nonce;
        if (els.roundMovesHash) els.roundMovesHash.textContent = data.movesHash;
        if (els.roundHmac) els.roundHmac.textContent = data.hmac;
        if (els.roundStatus) {
            els.roundStatus.className = "badge bg-primary";
            els.roundStatus.textContent = "Коммит готов";
        }
        if (els.outcomeBanner) {
            els.outcomeBanner.className = "alert alert-light border mb-3";
            els.outcomeBanner.textContent = "Коммит зафиксирован сервером. Выберите свой ход.";
        }
    } catch (err) {
        if (els.roundStatus) {
            els.roundStatus.className = "badge bg-danger";
            els.roundStatus.textContent = "Ошибка";
        }
        if (els.outcomeBanner) {
            els.outcomeBanner.className = "alert alert-danger mb-3";
            els.outcomeBanner.textContent = err instanceof Error ? err.message : "Ошибка запуска раунда";
        }
    } finally {
        state.busy = false;
        renderMovesBoard();
    }
}

async function playRound(playerMoveIndex) {
    if (!state.currentRound || state.busy) return;
    state.busy = true;
    renderMovesBoard();

    try {
        const res = await fetch("/api/round/play", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                roundId: state.currentRound.roundId,
                playerMoveIndex,
                moves: state.moves
            })
        });
        const data = await res.json();
        if (!res.ok) throw new Error(data.message || "Ошибка завершения раунда");

        state.lastPlayResult = data;
        if (els.roundStatus) {
            els.roundStatus.className = "badge bg-secondary";
            els.roundStatus.textContent = "Раунд завершён";
        }

        const label = data.outcome === "win" ? "Победа!" : data.outcome === "lose" ? "Поражение" : "Ничья";
        const alertClass = data.outcome === "win" ? "alert-success" : data.outcome === "lose" ? "alert-warning" : "alert-secondary";
        if (els.outcomeBanner) {
            els.outcomeBanner.className = `alert ${alertClass} mb-3`;
            els.outcomeBanner.textContent = `${label} Вы: ${data.playerMove} — Компьютер: ${data.computerMove}`;
        }

        if (els.playerMove) els.playerMove.textContent = data.playerMove;
        if (els.computerMove) els.computerMove.textContent = data.computerMove;
        if (els.proofSecret) els.proofSecret.textContent = data.proof.secretKey;
        if (els.proofDetails) els.proofDetails.classList.remove("d-none");

        if (els.btnVerifyProof) els.btnVerifyProof.disabled = false;
        if (els.btnTamperTest) els.btnTamperTest.disabled = false;

        await runVerification(data.proof, data.computerMoveIndex, state.moves);
    } catch (err) {
        if (els.outcomeBanner) {
            els.outcomeBanner.className = "alert alert-danger mb-3";
            els.outcomeBanner.textContent = err instanceof Error ? err.message : "Ошибка хода";
        }
    } finally {
        state.busy = false;
        renderMovesBoard();
    }
}

async function runVerification(proof, computerMoveIndex, moves) {
    if (!state.lastPlayResult) return;
    const result = await verifyRoundProof(
        state.lastPlayResult.roundId,
        computerMoveIndex,
        moves,
        proof
    );
    if (result.error) {
        if (els.proofMovesMatch) els.proofMovesMatch.textContent = "Ошибка проверки";
        if (els.proofHmacValid) {
            els.proofHmacValid.textContent = result.error;
            els.proofHmacValid.className = "text-danger fw-bold";
        }
        return;
    }
    if (els.proofMovesMatch) els.proofMovesMatch.textContent = result.movesMatchesProof ? "Да" : "Нет";
    if (els.proofHmacValid) {
        els.proofHmacValid.textContent = result.hmacValid ? "VALID" : "INVALID";
        els.proofHmacValid.className = result.valid ? "text-success fw-bold" : "text-danger fw-bold";
    }
}

// События настроек
els.btnToggleSettings?.addEventListener("click", () => {
    els.settingsPanel?.classList.toggle("d-none");
    dragController?.render();
});

els.btnAddPair?.addEventListener("click", async () => {
    if (els.settingsError) els.settingsError.textContent = "";
    const next = [...state.moves];
    next.push(pickUniqueName(next));
    next.push(pickUniqueName(next));
    state.moves = next;
    saveMoves(state.moves);
    dragController?.render();
    renderMovesBoard();
    await startRound();
});

els.btnRemovePair?.addEventListener("click", async () => {
    if (state.moves.length <= 3) {
        if (els.settingsError) els.settingsError.textContent = "Минимум 3 хода.";
        return;
    }
    if (els.settingsError) els.settingsError.textContent = "";
    state.moves = state.moves.slice(0, -2);
    saveMoves(state.moves);
    dragController?.render();
    renderMovesBoard();
    await startRound();
});

els.btnResetMoves?.addEventListener("click", async () => {
    if (els.settingsError) els.settingsError.textContent = "";
    state.moves = [...DEFAULT_MOVES];
    saveMoves(state.moves);
    dragController?.render();
    renderMovesBoard();
    await startRound();
});

function setSettingsError(message = "") {
    if (els.settingsError) els.settingsError.textContent = message;
}

async function addCustomMove() {
    setSettingsError("");
    const raw = (els.newMoveInput?.value ?? "").replace(/\s+/g, " ").trim();

    if (!raw) {
        setSettingsError("Введите название хода.");
        return;
    }

    const exists = state.moves.some((m) => m.toLowerCase() === raw.toLowerCase());
    if (exists) {
        setSettingsError("Такой ход уже есть в списке.");
        return;
    }

    state.moves = [...state.moves, raw];
    if (els.newMoveInput) {
        els.newMoveInput.value = "";
        els.newMoveInput.focus();
    }

    dragController?.render();
    renderMovesBoard();

    if (state.moves.length < 3 || state.moves.length % 2 === 0) {
        setSettingsError(
            `Добавлено (${state.moves.length}). Для старта раунда нужно нечётное N >= 3 — добавьте ещё 1 ход.`
        );
        return;
    }

    saveMoves(state.moves);
    await startRound();
}

els.btnAddCustomMove?.addEventListener("click", addCustomMove);
els.newMoveInput?.addEventListener("keydown", (e) => {
    if (e.key === "Enter") {
        e.preventDefault();
        addCustomMove();
    }
});

// Проверка и симуляция подделки
els.btnVerifyProof?.addEventListener("click", async () => {
    if (!state.lastPlayResult) return;
    await runVerification(
        state.lastPlayResult.proof,
        state.lastPlayResult.computerMoveIndex,
        state.moves
    );
});

els.btnTamperTest?.addEventListener("click", async () => {
    if (!state.lastPlayResult) return;
    const tamperedIndex = (state.lastPlayResult.computerMoveIndex + 1) % state.moves.length;
    await runVerification(
        state.lastPlayResult.proof,
        tamperedIndex,
        state.moves
    );
});

// Новый коммит
els.btnNewRound?.addEventListener("click", startRound);

// AI-помощник
els.btnAskAssistant?.addEventListener("click", async () => {
    const question = els.assistantQuestion?.value.trim();
    if (!question) return;

    if (els.btnAskAssistant) els.btnAskAssistant.disabled = true;
    if (els.assistantMeta) els.assistantMeta.textContent = "Запрос...";
    try {
        const res = await fetch("/api/assistant/ask", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ question, moves: state.moves })
        });
        const data = await res.json();
        if (!res.ok) throw new Error(data.message || "Ошибка ассистента");
        if (els.assistantMeta) els.assistantMeta.textContent = `Режим: ${data.mode}`;
        if (els.assistantAnswer) els.assistantAnswer.textContent = data.answer;
    } catch (err) {
        if (els.assistantMeta) els.assistantMeta.textContent = "Ошибка";
        if (els.assistantAnswer) {
            els.assistantAnswer.textContent = err instanceof Error ? err.message : "Не удалось получить ответ";
        }
    } finally {
        if (els.btnAskAssistant) els.btnAskAssistant.disabled = false;
    }
});

// Старт
dragController?.render();
renderMovesBoard();
startRound();

