# Deploy to Fly.io and Neon

One Docker container serves both the API and the React app on Fly.io. Neon hosts the PostgreSQL database.

## First deployment

1. **Create the database.** In [Neon](https://neon.com), create a project with PostgreSQL 18 in **AWS US East 1 (N. Virginia)**, which is close to the Fly.io region in `fly.toml`. Under **Connect**, turn connection pooling off, choose **.NET**, and copy the connection string.
2. **Install the Fly.io command line tool** and sign in with `fly auth login`. Add a card to the account: without one, Fly.io stops the app after five minutes.
3. **Create the app.** Names are shared by everyone on Fly.io. If this one is taken, choose another and change `app` in `fly.toml`.

   ```powershell
   fly apps create meet-planner-lp
   ```

4. **Store the connection string as a secret.** Run this in your own terminal, paste the string when asked, and press Enter. It is not shown or saved in the command history.

   ```powershell
   $s = Read-Host 'Neon connection string' -AsSecureString; "ConnectionStrings__Default=$([Net.NetworkCredential]::new('', $s).Password)" | fly secrets import
   ```

5. **Deploy with one server.** The default is two, which would go over the free allowance.

   ```powershell
   fly deploy --ha=false
   ```

The app creates its database tables when it first starts.

## Updates

Run `fly deploy --ha=false` again. Check that `fly status` still lists one machine.

## Costs

Prices were checked in December 2026.

- Fly.io's free plan covers $5 of usage a month, and this server costs $3.69. If usage passes $5, the **whole month** is billed.
- Neon's free plan includes 100 compute hours a month and 1 GB of storage. The database sleeps after five idle minutes. The health check avoids the database so that it can.

## If you change hosts

- `ClientIpHeader` names the header that holds the visitor's address, used to limit sign-in attempts. Only set it to a header that the host's proxy always overwrites.
- Database changes are applied when the app starts, which is safe with one server. With more, apply them as a separate step first.
