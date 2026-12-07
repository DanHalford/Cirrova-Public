# Email Templates

Email templates are stored in `src/Cirrova.Api/EmailTemplates/` as plain HTML files. At runtime they are copied to the application output directory and loaded by `EmailTemplateRenderer` (`Cirrova.Infrastructure/Email/EmailTemplateRenderer.cs`).

## How it works

When an email is sent, `EmailTemplateRenderer.Render(templateName, tokens)` is called with the template filename and a dictionary of replacement values. Any `{{placeholder}}` token in the template is replaced with the corresponding value, which is HTML-encoded automatically. Tokens with no matching entry in the dictionary are left as-is.

To modify an email's content, edit the relevant HTML file in the `EmailTemplates` directory. No code changes are required unless you need to add or remove a placeholder.

## Templates

| File | Used when |
|---|---|
| `test.html` | Owner sends a test email to verify organisation email settings |
| `invite-new-user.html` | A new user is invited with a username and temporary password |
| `invite-new-user-sso.html` | A new user is invited and their account is SSO-only |
| `invite-existing-user.html` | An existing Cirrova user is added to an organisation |
| `password-reset.html` | An admin resets a member's password |

## Replacement variables

### `test.html`

| Variable | Description |
|---|---|
| `{{organisation_name}}` | Name of the organisation |
| `{{sender_address}}` | Configured sender email address for the organisation |

### `invite-new-user.html`

| Variable | Description |
|---|---|
| `{{user_name}}` | Display name of the invited user |
| `{{inviter_name}}` | Display name of the person who sent the invitation |
| `{{organisation_name}}` | Name of the organisation |
| `{{email}}` | Email address of the invited user |
| `{{password}}` | Temporary password assigned to the user |
| `{{login_url}}` | URL of the Cirrova login page |

### `invite-new-user-sso.html`

| Variable | Description |
|---|---|
| `{{user_name}}` | Display name of the invited user |
| `{{inviter_name}}` | Display name of the person who sent the invitation |
| `{{organisation_name}}` | Name of the organisation |
| `{{login_url}}` | URL of the Cirrova login page |

### `invite-existing-user.html`

| Variable | Description |
|---|---|
| `{{user_name}}` | Display name of the user |
| `{{inviter_name}}` | Display name of the person who added the user |
| `{{organisation_name}}` | Name of the organisation |
| `{{login_url}}` | URL of the Cirrova login page |

### `password-reset.html`

| Variable | Description |
|---|---|
| `{{user_name}}` | Display name of the user whose password was reset |
| `{{admin_name}}` | Display name of the admin who performed the reset |
| `{{organisation_name}}` | Name of the organisation |
| `{{email}}` | Email address of the user |
| `{{password}}` | New temporary password |
| `{{login_url}}` | URL of the Cirrova login page |
