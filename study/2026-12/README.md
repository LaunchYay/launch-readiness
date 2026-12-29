# What 385 home pages of fresh products lack

We ran `check_page.py` on the home pages of products that were posted on Show HN in November 2026.

- The posts of that month led to 1,599 different home pages on a site of their own. We left out code repositories, app stores, free addresses such as yourproduct.vercel.app, and sites with more than three posts. We drew 400 of the 1,599 by chance.
- 385 of them gave a page on 29 December 2026. 4 gave an error, and 11 couldn't be read.

| What was missing | Pages of 385 |
|---|---|
| No share picture: a shared link shows no picture | 80 |
| A share picture that doesn't open | 2 |
| Fewer than 40 words in the HTML that the server sends | 54 |
| No words at all in that HTML | 37 |
| No description | 17 |
| At least one of: no working share picture, no description, fewer than 40 words | 114 |

**How we checked the count:** we opened the same pages in a real browser with JavaScript off, and its answers were the same. 15 sites turned that browser away; for those we have the script's word alone.

**What it doesn't say:** the pages were read some weeks after their launch, so some may have changed since. It says nothing about whether a launch did better or worse. Pages behind a wall for programs count as not read.
