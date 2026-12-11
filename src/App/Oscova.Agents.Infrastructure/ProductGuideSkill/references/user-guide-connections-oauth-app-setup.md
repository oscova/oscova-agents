# Set up the Google and Microsoft OAuth apps

Create an OAuth app at Google or Microsoft before users connect their accounts or start a Gmail or Outlook channel. As administrator, save each provider's client ID and client secret in Oscova.

> **Note:**
> An OAuth app is the provider's record of Oscova. It holds the addresses Oscova may return to after sign-in and the permissions Oscova may ask for. Each user still signs in to their own account.

## What goes where in Oscova

Copy the client ID and client secret from the following fields.

| Oscova field | Google: copy from | Microsoft: copy from | Never paste |
|---|---|---|---|
| Client ID | **Clients >** your client > **Client ID**, ending in `.apps.googleusercontent.com` | **Overview > Application (client) ID**, a GUID | Microsoft's **Directory (tenant) ID**, **Object ID** or **Secret ID** |
| Client secret | The **Client secret** on the create screen, starting with `GOCSPX-` | **Certificates & secrets >** the secret's **Value** column | Microsoft's **Secret ID**, which looks like a GUID and is not the secret |

1. Paste the client ID and secret into **Settings > Administration > Manage providers**.
2. Save and reload the page.
3. Check that the displayed client ID matches the one you entered.

## Redirect URIs

Register a redirect URI for each address users open Oscova from. The provider returns to that URI after sign-in.

| Provider | Redirect URI | Example |
|---|---|---|
| Google | `<app address>/api/oauth/google/callback` | `http://localhost:11417/api/oauth/google/callback` |
| Microsoft | `<app address>/api/oauth/microsoft/callback` | `http://localhost:11417/api/oauth/microsoft/callback` |

Google accepts `http` only for `localhost`. A LAN address such as `http://192.168.1.20:11417` or any raw IP address is rejected, so remote access needs an `https` host name.

Microsoft ignores the port for `localhost`.

## Google

Open the Google Cloud console and go to **Google Auth Platform**.

1. Pick a project in the project picker, or create one with **New project**.
   For a new project, select **Get started** and fill in **App name**, **User support email**, **Audience: External** and **Contact information**, accept the user data policy and select **Create**.
2. Open **Clients > Create client**.
   - **Application type:** **Web application**. A Desktop client cannot accept Oscova's callback.
   - **Name:** any name, such as `Oscova`. Only the console shows it.
   - **Authorized redirect URIs:** add each redirect URI from the section above.
   - Select **Create**.
3. Copy the **Client ID** and **Client secret** from the result screen. The secret is shown in full only once. Use **Add secret** if you lose it.
4. Under **APIs & Services > Enable APIs and services**, enable **Gmail API**, **Google Calendar API** and **YouTube Data API v3**.
5. Open **Data Access > Add or remove scopes > Manually add scopes**, paste this list, select **Add to table**, then **Update**, then **Save**:
   `openid, https://www.googleapis.com/auth/userinfo.email, https://www.googleapis.com/auth/userinfo.profile, https://www.googleapis.com/auth/gmail.modify, https://www.googleapis.com/auth/gmail.send, https://www.googleapis.com/auth/calendar.readonly, https://www.googleapis.com/auth/youtube.readonly`
6. Under **Branding**, set **App name** to the name users should see on the consent screen and select **Save**.
7. Under **Audience > Test users > Add users**, add every Google account that will sign in, including a Gmail channel mailbox, and select **Save**.
8. Paste the client ID and secret into Oscova as described above, then connect from **Connected Accounts** or a Gmail channel page.

The following limits apply while the publishing status is **Testing**.

| Testing condition | What users see |
|---|---|
| Access | Only listed test users can sign in (up to 100). |
| Consent screen | Test users see "Google hasn't verified this app" and continue through **Advanced**. |
| Refresh tokens | Expire after 7 days. Users reconnect weekly. |

## Microsoft

Open the Azure portal and go to **App registrations**.

App registration needs a directory. A personal Microsoft account without one gets a **Default Directory** through the free Azure sign-up.

1. Select **New registration**.
   - **Name:** any name, such as `Oscova`.
   - **Supported account types:** **Any Entra ID Tenant + Personal Microsoft accounts**. Outlook.com and other personal accounts need this choice.
   - **Redirect URI:** platform **Web**, with the Microsoft redirect URI from the section above.
   - Select **Register**.
2. On **Overview**, copy the **Application (client) ID**.
3. Open **API permissions > Add a permission > Microsoft Graph > Delegated permissions**, tick `email`, `offline_access`, `openid`, `profile`, `Mail.ReadWrite`, `Mail.Send` and `Tasks.ReadWrite`, and select **Add permissions**. `User.Read` is already listed. None needs admin consent.
4. Open **Certificates & secrets > Client secrets > New client secret**, enter a description, pick an expiry of up to 24 months and select **Add**.
   Copy the **Value** immediately. Microsoft shows it only once.
5. Paste the client ID and secret value into Oscova as described above, then connect from **Connected Accounts** or an Outlook channel page.

Microsoft has no test-user list. Any personal Microsoft account can sign in.

Work or school accounts in another organization may need that organization's admin to approve the app.

## Troubleshooting

| Problem | Cause or action |
|---|---|
| `redirect_uri_mismatch` | The address you opened Oscova from is not registered. Add its redirect URI. Changes can take from five minutes to a few hours to apply. |
| `unauthorized_client` | The client ID Oscova sent is not an app that accepts personal accounts. Usually an old client ID is still saved, or a new app has not propagated yet. |
| `invalid_client` after sign-in | The secret is wrong or expired. At Microsoft this is most often the **Secret ID** pasted instead of the **Value**. |
| Sign-in and refresh stop working at Microsoft | The client secret expired. Add a new secret and save its value in Oscova. |
| The consent screen shows an old app name | Change **Branding > App name** in Google. It belongs to the whole project. |
| A Google client disappeared | Google deletes clients unused for six months, after an email warning. |

## Related articles

- [Connected accounts](references/user-guide-connections-connected-accounts.md)
- [Email channels](references/user-guide-connections-email-channels.md)
