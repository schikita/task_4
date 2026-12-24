function hexToBytes(hex) {
    const clean = String(hex ?? "").trim().toLowerCase();
    if (clean.length === 0 || clean.length % 2 !== 0 || !/^[0-9a-f]+$/.test(clean)) {
        throw new Error("Invalid hex string");
    }

    const bytes = new Uint8Array(clean.length / 2);
    for (let i = 0; i < bytes.length; i++) {
        bytes[i] = parseInt(clean.slice(i * 2, i * 2 + 2), 16);
    }
    return bytes;
}

function bytesToHex(buffer) {
    return Array.from(new Uint8Array(buffer))
        .map((b) => b.toString(16).padStart(2, "0"))
        .join("");
}

function constantTimeEqualHex(a, b) {
    const x = String(a ?? "").trim().toLowerCase();
    const y = String(b ?? "").trim().toLowerCase();
    if (x.length === 0 || x.length !== y.length) return false;
    let diff = 0;
    for (let i = 0; i < x.length; i++) {
        diff |= x.charCodeAt(i) ^ y.charCodeAt(i);
    }
    return diff === 0;
}

export async function computeMovesHashBrowser(moves) {
    const canonicalJson = JSON.stringify(moves);
    const data = new TextEncoder().encode(canonicalJson);
    const digest = await crypto.subtle.digest("SHA-256", data);
    return bytesToHex(digest);
}

export async function verifyRoundProof(roundId, computerMoveIndex, moves, proof) {
    if (!proof || typeof proof !== "object") {
        return { valid: false, hmacValid: false, movesMatchesProof: false, error: "Missing proof" };
    }

    const computedMovesHash = await computeMovesHashBrowser(moves);
    const movesMatchesProof = constantTimeEqualHex(computedMovesHash, proof.movesHash);

    try {
        const keyBytes = hexToBytes(proof.secretKey);
        const cryptoKey = await crypto.subtle.importKey(
            "raw",
            keyBytes,
            { name: "HMAC", hash: "SHA-256" },
            false,
            ["sign"]
        );

        const message = `${roundId}|${proof.movesHash}|${proof.nonce}|${computerMoveIndex}`;
        const signature = await crypto.subtle.sign(
            "HMAC",
            cryptoKey,
            new TextEncoder().encode(message)
        );
        const computedHmac = bytesToHex(signature);
        const hmacValid = constantTimeEqualHex(computedHmac, proof.hmac);

        return {
            valid: hmacValid && movesMatchesProof,
            hmacValid,
            movesMatchesProof,
            computedHmac,
            computedMovesHash
        };
    } catch (err) {
        return {
            valid: false,
            hmacValid: false,
            movesMatchesProof,
            error: err instanceof Error ? err.message : "HMAC verification failed"
        };
    }
}
