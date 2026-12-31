# Next update after 2.0.0

## Map scraped genres per site

Let users map a site's genre names to existing Bookmark App genres. For
example, when AsuraScans lists **Murim**, apply **Martial Arts** to the
bookmark. Other sites should keep their own matching rules.

Proposed JSON for `fields.genres` in the AsuraScans config, using an
illustrative selector. Version 2.0.0 does not support `mappings`.

```json
{
  "mode": "multiple",
  "selector": ".genres a",
  "mappings": [
    { "from": "Murim", "to": "Martial Arts" }
  ]
}
```

Suggested behavior for both `multiple` and `individual` modes

- Check the optional mappings first, ignoring capitalization.
- Keep [existing matching behavior](../GUIDE.md#matching-genres) for unmapped names and configs without mappings.
- Apply Martial Arts once if the site lists both Murim and Martial Arts.
- If a mapping points to a missing app genre, skip it without creating a genre.
