# Fixtures

Synthetic test data. The JSON shape comes from real API responses, but place names and coordinates were replaced,
so the numbers are **not** observations for the named city.

`met-forecast.json` and `met-sunrise.json` are unmodified MET Norway responses for central Tokyo, recorded 2026-12-26
(data from MET Norway, CC BY 4.0). Responses of the providers that need an API key are written by hand from their public
documentation, inside `KeyedProviderTests.cs`: they have not been recorded with a real account.
