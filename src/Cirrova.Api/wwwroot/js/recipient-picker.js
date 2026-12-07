/**
 * RecipientPicker — Outlook-style pill-based recipient selection.
 *
 * Usage:
 *   const picker = new RecipientPicker('my-container-id');
 *   picker.setMembers([{ userId, displayName, email, isDisabled }]);
 *   picker.setSelectedIds(['guid1', 'guid2']);
 *   const ids = picker.getSelectedIds();
 *   picker.reset();
 */
class RecipientPicker {
    constructor(containerId, options = {}) {
        this._container = document.getElementById(containerId);
        if (!this._container) throw new Error(`RecipientPicker: element #${containerId} not found`);
        this._placeholder = options.placeholder || 'Search by name or email\u2026';
        this._members = [];
        this._selectedIds = new Set();
        this._render();
    }

    /** Provide the full member list. Call before setSelectedIds. */
    setMembers(members) {
        this._members = (members || []).filter(m => !m.isDisabled);
        this._renderPills();
    }

    /** Pre-select member IDs (e.g. when editing an existing record). */
    setSelectedIds(ids) {
        this._selectedIds = new Set(ids || []);
        this._renderPills();
    }

    /** Returns the currently selected user ID array. */
    getSelectedIds() {
        return Array.from(this._selectedIds);
    }

    /** Clear all selections and the search input. */
    reset() {
        this._selectedIds = new Set();
        this._input.value = '';
        this._closeDropdown();
        this._renderPills();
    }

    // ── Private ──────────────────────────────────────────────────────────────

    _render() {
        this._container.classList.add('recipient-picker-wrap');

        this._field = document.createElement('div');
        this._field.className = 'recipient-picker-field form-control';

        this._input = document.createElement('input');
        this._input.type = 'text';
        this._input.className = 'recipient-picker-input';
        this._input.placeholder = this._placeholder;
        this._input.autocomplete = 'off';

        this._field.appendChild(this._input);

        this._dropdown = document.createElement('div');
        this._dropdown.className = 'recipient-picker-dropdown';

        this._container.appendChild(this._field);
        this._container.appendChild(this._dropdown);

        // Click anywhere in the field focuses the input
        this._field.addEventListener('click', () => this._input.focus());

        // Toggle focus ring class on the field
        this._input.addEventListener('focus', () => this._field.classList.add('focused'));
        this._input.addEventListener('blur', () => {
            this._field.classList.remove('focused');
            // Delay so mousedown on a dropdown option can fire first
            setTimeout(() => this._closeDropdown(), 150);
        });

        this._input.addEventListener('input', () => this._onInput());
        this._input.addEventListener('keydown', (e) => this._onKeydown(e));
    }

    _onInput() {
        const q = this._input.value.trim().toLowerCase();
        if (!q) { this._closeDropdown(); return; }

        const matches = this._members.filter(m =>
            !this._selectedIds.has(m.userId) &&
            (m.displayName.toLowerCase().includes(q) || (m.email || '').toLowerCase().includes(q))
        ).slice(0, 8);

        this._dropdown.innerHTML = '';

        if (matches.length === 0) { this._closeDropdown(); return; }

        matches.forEach(m => {
            const opt = document.createElement('div');
            opt.className = 'recipient-picker-option';

            const nameSpan = document.createElement('span');
            nameSpan.className = 'option-name';
            nameSpan.textContent = m.displayName;

            const emailSpan = document.createElement('span');
            emailSpan.className = 'option-email';
            emailSpan.textContent = m.email || '';

            opt.appendChild(nameSpan);
            opt.appendChild(emailSpan);

            opt.addEventListener('mousedown', (e) => {
                e.preventDefault(); // prevent blur before select fires
                this._selectById(m.userId);
            });

            this._dropdown.appendChild(opt);
        });

        this._dropdown.classList.add('shown');
    }

    _onKeydown(e) {
        const opts = Array.from(this._dropdown.querySelectorAll('.recipient-picker-option'));

        switch (e.key) {
            case 'ArrowDown': {
                e.preventDefault();
                if (!opts.length) return;
                const active = this._dropdown.querySelector('.recipient-picker-option.active');
                if (active) {
                    active.classList.remove('active');
                    (active.nextElementSibling || opts[0]).classList.add('active');
                } else {
                    opts[0].classList.add('active');
                }
                break;
            }
            case 'ArrowUp': {
                e.preventDefault();
                if (!opts.length) return;
                const active = this._dropdown.querySelector('.recipient-picker-option.active');
                if (active) {
                    active.classList.remove('active');
                    (active.previousElementSibling || opts[opts.length - 1]).classList.add('active');
                } else {
                    opts[opts.length - 1].classList.add('active');
                }
                break;
            }
            case 'Enter': {
                e.preventDefault();
                e.stopPropagation();
                const active = this._dropdown.querySelector('.recipient-picker-option.active');
                if (active) active.dispatchEvent(new MouseEvent('mousedown'));
                break;
            }
            case 'Escape':
                e.preventDefault();
                e.stopPropagation();
                this._input.value = '';
                this._closeDropdown();
                break;
            case 'Backspace':
                if (!this._input.value) {
                    const ids = Array.from(this._selectedIds);
                    if (ids.length > 0) this._removeId(ids[ids.length - 1]);
                }
                break;
        }
    }

    _selectById(userId) {
        if (!userId || this._selectedIds.has(userId)) return;
        this._selectedIds.add(userId);
        this._input.value = '';
        this._closeDropdown();
        this._renderPills();
        this._input.focus();
    }

    _removeId(userId) {
        this._selectedIds.delete(userId);
        this._renderPills();
    }

    _renderPills() {
        // Remove existing pills (everything before the input)
        this._field.querySelectorAll('.recipient-pill').forEach(p => p.remove());

        for (const uid of this._selectedIds) {
            const member = this._members.find(m => m.userId === uid);
            const label = member ? member.displayName : uid;

            const pill = document.createElement('span');
            pill.className = 'recipient-pill';

            const nameSpan = document.createElement('span');
            nameSpan.textContent = label;

            const removeBtn = document.createElement('button');
            removeBtn.type = 'button';
            removeBtn.className = 'btn-close btn-close-sm';
            removeBtn.setAttribute('aria-label', `Remove ${label}`);
            removeBtn.setAttribute('data-bs-theme', 'dark'); // forces white × icon
            removeBtn.addEventListener('click', (e) => {
                e.stopPropagation();
                this._removeId(uid);
            });

            pill.appendChild(nameSpan);
            pill.appendChild(removeBtn);

            // Insert each pill before the text input
            this._field.insertBefore(pill, this._input);
        }

        this._input.placeholder = this._selectedIds.size > 0 ? '' : this._placeholder;
    }

    _closeDropdown() {
        this._dropdown.classList.remove('shown');
        this._dropdown.querySelector('.recipient-picker-option.active')?.classList.remove('active');
    }
}
