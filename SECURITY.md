## Secrets management and repository safety

This repository previously contained secrets in `appsettings.json`. The history has been cleaned locally and pushed to remote, but follow these steps to keep secrets out of the repo.

1. Rotate compromised credentials immediately (DB password, Stripe, Razorpay).

2. Use environment variables or `dotnet user-secrets` for development instead of committing secrets:

   - Initialize user-secrets (in project folder):

     ```powershell
     dotnet user-secrets init
     dotnet user-secrets set "PaymentSettings:Razorpay:KeySecret" "<secret>"
     dotnet user-secrets set "PaymentSettings:Razorpay:WebhookSecret" "<secret>"
     dotnet user-secrets set "ConnectionStrings:MyDatabase" "Server=...;User ID=...;Password=...;"
     ```

   - Or set environment variables (PowerShell - current session):

     ```powershell
     $env:PaymentSettings__Razorpay__KeySecret = "<secret>"
     $env:PaymentSettings__Razorpay__WebhookSecret = "<secret>"
     $env:ConnectionStrings__MyDatabase = "Server=...;User ID=...;Password=...;"
     ```

3. Enable the repository pre-commit hook locally (this repo contains hooks in `.githooks`):

   ```powershell
   git config core.hooksPath .githooks
   ```

   This will activate the included pre-commit hook that scans staged files for common secret patterns.

4. Add secret scanning in CI and enable GitHub secret scanning for the organization/repo.

5. Educate contributors: if a force-push rewrote `main`, colleagues should re-clone or run:

   ```bash
   git fetch --all
   git reset --hard origin/main
   ```
