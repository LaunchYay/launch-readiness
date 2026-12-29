# What 386 home pages of fresh products lack

We ran `check_page.py` on the home pages of products that were posted on Show HN in November 2026.

- The posts of that month led to 1,599 different home pages on a site of their own. We left out code repositories, app stores, free addresses such as yourproduct.vercel.app, and sites with more than three posts. We drew 400 of the 1,599 by chance.
- 386 pages opened on 29 December 2026. 14 didn't.

| What was missing | Pages of 386 |
|---|---|
| No share picture: a shared link shows no picture | 81 |
| A share picture that doesn't open | 3 |
| Fewer than 40 words in the HTML that the server sends | 55 |
| No words at all in that HTML | 37 |
| No description | 20 |
| No title, or one that is still a default | 5 |
| At least one of: no working share picture, no description, fewer than 40 words | 116 |

**What it doesn't say:** the pages were read some weeks after their launch, so some may have changed since. It says nothing about whether a launch did better or worse. Pages behind a wall for programs count as not opened.
