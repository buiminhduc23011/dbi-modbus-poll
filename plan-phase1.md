# Phase 1

1. Own sessions and reconnect supervisors by profile ID. Bind each window and poll runner to its block and round-trip all profiles.
2. Add send-only transactions for broadcasts and retain response validation for addressed writes.
3. Extend serial masters with framed raw PDU/ADU transactions, including checksum, unit, function and exception checks.
4. Apply echo removal, RTS timing and TCP keepalive. Verify with isolated peers and serial fixtures.
5. Gate Phase 2 on clean Debug/Release builds, polling and driver tests.
