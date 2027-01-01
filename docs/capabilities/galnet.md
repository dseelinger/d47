---
title: GalNet
group: Knowledge
nav_order: 162
---

<!--
  Authoring rules for both bands are in the comment on engineers.md. The how-to band uses
  d47-howto because HelpLibrary.Band takes the first d47-eli5 div in the file.
-->
<details class="d47-band" open>
<summary>How to use it</summary>
<div class="d47-howto"><div class="d47-frame">
<p class="intro">Two questions: what is new, and read me that one.</p>
<section>
<h2><span class="num">1</span> Ask what is on GalNet.</h2>
<p class="say">Say "what's on galnet".</p>
<p class="expect">D47 names the three newest articles with their in-game dates.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what's on galnet</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">It answers from the articles kept on this PC and needs no model.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">"Galnet headlines" and "any galnet news" ask the same thing.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Have the newest read out.</h2>
<p class="say">Say "read the latest galnet article".</p>
<p class="expect">D47 reads the title, the in-game date and the whole article.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a request to read the latest article">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">read the latest galnet article</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"Read galnet" does the same.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">To search by word or date, or pick an article by title, ask the model.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Give the first fetch time after the first launch. It reads up to two years of articles.</p>
<p class="expect">Before the first fetch finishes, D47 says "No GalNet articles are kept yet."; ask again once it has.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Before the first fetch there is nothing to read.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Nothing kept yet means nothing to read.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">D47 fetches at start and every hour, and keeps what it fetches.</text>
</svg>
</section>
</div></div>
</details>

<!--
  The ELI5 band. Rules in the comment on engineers.md: no blank lines, never four spaces of
  indent, well-formed XML with no HTML entities, nothing below font-size 14, and colours are
  the nine Palette roles and nothing else.
-->
<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">D47 keeps its own copy of GalNet and answers from that copy.</p>
<section>
<h2><span class="num">1</span> The model gets the matches, not the whole archive.</h2>
<svg viewBox="0 0 880 240" role="img" aria-label="A search sends three full articles and seven titles to the model, not the whole archive">
 <rect x="20" y="44" width="250" height="96" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="145" y="84" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text-muted)">THE ARCHIVE</text>
 <text x="145" y="114" text-anchor="middle" font-size="14" fill="var(--text-muted)">up to two years, never sent whole</text>
 <rect x="310" y="44" width="250" height="96" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="435" y="84" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">A SEARCH</text>
 <text x="435" y="114" text-anchor="middle" font-size="14" fill="var(--text-muted)">title matches rank first</text>
 <rect x="600" y="44" width="260" height="96" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="730" y="84" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">THREE ARTICLES</text>
 <text x="730" y="114" text-anchor="middle" font-size="14" fill="var(--text-muted)">and seven titles</text>
 <text x="440" y="190" text-anchor="middle" font-size="16" fill="var(--text)">The model asks for any other article by title.</text>
</svg>
<p class="body">A search returns the full text of the three best matches and the title of up to seven more. The model reads any other article by calling <code>get_galnet_article</code> with its title. With no query the reply is <code>The latest on GalNet:</code> and the three newest titles.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="privacy.html"><span class="ct">Privacy →</span><span class="cd">What the GalNet request sends, and what reaches your model.</span></a>
<a class="card" href="callouts.html"><span class="ct">Callouts →</span><span class="cd">The headline said when a new article arrives.</span></a>
</div>
</div>
</div></div>

## The details

D47 keeps the GalNet articles it fetched in `data\galnet.json`. These two tools read that file. They
make no network request.

### Ask for it

> "what's on galnet"
> "galnet headlines"
> "any galnet news"
> "read galnet"
> "read the galnet article"
> "read the latest galnet article"

```text
The latest on GalNet: Faulcon DeLacy Announces Anaconda Mk II, 12 MAR 3310; Aegis Reports Thargoid Activity, 11 MAR 3310; and Pilots Federation Updates Rank Titles, 10 MAR 3310.
```

Both tools answer from the kept articles. With nothing kept, D47 says "No GalNet articles are kept
yet." D47 fetches new articles at start and every hour while it runs, and the first time also
up to two years of older ones.

### What Directive 47 can do about it

#### `search_galnet`

With no query, the three newest by title and in-game date. With a query, articles ranked by how many
query words they contain: a match in the title counts more than one in the body, newer wins a tie,
case is ignored, a query word matches the start of an article word, and words under three letters are
ignored. The result is the full text of the top three and the title and date of up to seven more.

`from` and `to` limit the answer to a range of dates, so "what was on galnet in March 3310" and
"search galnet for Thargoid between 3308 and 3309" both work. Each is a year, a month or a day, and a
month or a year covers the whole of it. In-game and real years both work: 3310 and 2024 are the same
year. With only one of them, the range is open at the other end. The language model turns "last week"
into dates.

With dates and no query, the articles in the range are named newest first, up to ten, with the total
when there are more. With dates and a query, only the articles in the range are ranked. When nothing
falls in the range, the answer gives the dates of the oldest and newest articles kept. For a date it
cannot read, or a range that ends before it starts, D47 says so and returns no articles.

```json
{"type":"object","properties":{"from":{"type":"string","description":"First date of the range: YYYY, YYYY-MM or YYYY-MM-DD, in-game or real year. Without to, the range runs to the newest article. For one day, month or year, give the same value in from and to."},"query":{"type":"string","description":"Words to look for in the article titles and text."},"to":{"type":"string","description":"Last date of the range, in the same forms; a month or year is included to its end. Without from, the range starts at the oldest article."}},"required":[],"additionalProperties":false}
```

#### `get_galnet_article`

With no title, the newest article. With a title, the article whose title matches best, ignoring case.
The answer is the title, the in-game date and the full text.

```json
{"type":"object","properties":{"title":{"type":"string","description":"All or part of the article\u0027s title."}},"required":[],"additionalProperties":false}
```
