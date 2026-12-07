// WebAuthn helpers for passkey registration and sign-in.
//
// The server sends WebAuthn options as JSON with base64url-encoded binary fields and expects
// the credential back in the same shape (the WebAuthn JSON serialisation). The conversion is
// done by hand rather than with PublicKeyCredential.parse*FromJSON so it works on every
// browser with WebAuthn, not just the newest.

function passkeysSupported() {
    return typeof window.PublicKeyCredential === 'function' && !!navigator.credentials;
}

async function passkeyAutofillSupported() {
    if (!passkeysSupported() || typeof PublicKeyCredential.isConditionalMediationAvailable !== 'function') return false;
    try { return await PublicKeyCredential.isConditionalMediationAvailable(); } catch { return false; }
}

function _b64urlToBuffer(value) {
    const b64 = value.replace(/-/g, '+').replace(/_/g, '/');
    const padded = b64 + '='.repeat((4 - b64.length % 4) % 4);
    const bin = atob(padded);
    const bytes = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
    return bytes.buffer;
}

function _bufferToB64url(buffer) {
    if (!buffer) return null;
    const bytes = new Uint8Array(buffer);
    let bin = '';
    for (let i = 0; i < bytes.length; i++) bin += String.fromCharCode(bytes[i]);
    return btoa(bin).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

// Drop null/undefined members — browsers reject explicit nulls for several optional fields.
function _compact(obj) {
    if (Array.isArray(obj)) return obj.map(_compact);
    if (obj && typeof obj === 'object') {
        const out = {};
        for (const [k, v] of Object.entries(obj)) if (v !== null && v !== undefined) out[k] = _compact(v);
        return out;
    }
    return obj;
}

function _toCreationOptions(json) {
    const o = _compact(json);
    o.challenge = _b64urlToBuffer(o.challenge);
    o.user = { ...o.user, id: _b64urlToBuffer(o.user.id) };
    o.excludeCredentials = (o.excludeCredentials || []).map(c => ({ ...c, id: _b64urlToBuffer(c.id) }));
    return o;
}

function _toRequestOptions(json) {
    const o = _compact(json);
    o.challenge = _b64urlToBuffer(o.challenge);
    o.allowCredentials = (o.allowCredentials || []).map(c => ({ ...c, id: _b64urlToBuffer(c.id) }));
    return o;
}

function _attestationToJson(cred) {
    return {
        id: cred.id,
        rawId: _bufferToB64url(cred.rawId),
        type: cred.type,
        response: {
            clientDataJSON: _bufferToB64url(cred.response.clientDataJSON),
            attestationObject: _bufferToB64url(cred.response.attestationObject),
            transports: typeof cred.response.getTransports === 'function' ? cred.response.getTransports() : []
        },
        clientExtensionResults: cred.getClientExtensionResults ? cred.getClientExtensionResults() : {}
    };
}

function _assertionToJson(cred) {
    return {
        id: cred.id,
        rawId: _bufferToB64url(cred.rawId),
        type: cred.type,
        response: {
            clientDataJSON: _bufferToB64url(cred.response.clientDataJSON),
            authenticatorData: _bufferToB64url(cred.response.authenticatorData),
            signature: _bufferToB64url(cred.response.signature),
            userHandle: _bufferToB64url(cred.response.userHandle)
        },
        clientExtensionResults: cred.getClientExtensionResults ? cred.getClientExtensionResults() : {}
    };
}

// True when the user dismissed the browser prompt (or it was aborted) — not worth an error.
function isPasskeyCancellation(err) {
    return err && (err.name === 'NotAllowedError' || err.name === 'AbortError');
}

// Registers a new passkey for the signed-in user. Returns the created passkey record.
async function registerPasskey(name) {
    const begin = await apiPost('/api/auth/passkeys/register/options', {});
    if (!begin.ok) {
        const body = await begin.json().catch(() => ({}));
        throw new Error(body.error || 'Could not start passkey registration.');
    }
    const { state, options } = await begin.json();

    const cred = await navigator.credentials.create({ publicKey: _toCreationOptions(options) });

    const r = await apiPost('/api/auth/passkeys/register', { state, name, credential: _attestationToJson(cred) });
    if (!r.ok) {
        const body = await r.json().catch(() => ({}));
        throw new Error(body.error || 'Could not save the passkey.');
    }
    return r.json();
}

// Runs passkey sign-in and returns the Response from POST /api/auth/login/passkey.
// Pass { conditional: true, signal } to run it as browser autofill on the email field.
async function signInWithPasskey({ conditional = false, signal } = {}) {
    const begin = await fetch('/api/auth/login/passkey/options', { method: 'POST' });
    if (!begin.ok) throw new Error('Could not start passkey sign-in.');
    const { state, options } = await begin.json();

    const request = { publicKey: _toRequestOptions(options) };
    if (conditional) request.mediation = 'conditional';
    if (signal) request.signal = signal;

    const cred = await navigator.credentials.get(request);

    return fetch('/api/auth/login/passkey', {
        method:  'POST',
        headers: { 'Content-Type': 'application/json' },
        body:    JSON.stringify({ state, credential: _assertionToJson(cred) })
    });
}
