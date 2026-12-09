---
name: contract-test-author
description: Write tests against ITransportAdapter/ISessionService/etc via the abstract base fixtures. Use when implementing or changing any interface implementation.
---

# Write tests against ITransportAdapter/ISessionService/etc via the abstract base fixtures

**When to use:** Use when implementing or changing any interface implementation.

**Recommended model tier:** mid

**Allowed paths:** Game/Packages/, Tests/

## Procedure
1. Subclass the abstract fixture in Tests/Runtime/ContractTestBases.cs
2. Run dotnet test for the pure part
3. Add a mutation: break the implementation on purpose, confirm a test fails, revert
4. Never weaken an assertion to pass

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
