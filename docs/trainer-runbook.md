# Trainer runbook — the two-day CarbonSim exercise

This runbook is for the person driving the exercise from the trainer console. It covers the setup
that has to happen before the room arrives, the session-by-session flow of the two days and which
console control each step uses, what to point out on the player screens, and how to get a run back
after a crash. It is written for this clone; the two-day shape follows the Vietnam trainer deck,
the wording and steps here are ours.

## 1. What the room is doing

Teams of two or three people run a company of one or more emitting units inside a cap-and-trade
system. Their objective is to comply at the lowest cost: abate, buy at the government auction, buy
or sell on the exchange, trade over the counter, and bank or surrender at the year end. Most
participants in the room are rule-based AI companies, so the market is never empty even when only a
handful of teams have registered.

The exercise is a set of virtual years. Each virtual year is divided into one section per auction
(four by default), one quarter of the virtual calendar each. A section opens with its auction window
and the rest of it is open trading on the auction's result, so the room always knows where it is:
the top bar shows the virtual date and the progress strip counts the year, the auction and the time
left. The default year is 20 minutes long and the auction window is the first 2:15 of each 5:00
section, as in the original, where the year's first auction is open as soon as the year starts.

## 2. Before the room arrives

### 2.1 Host configuration

The host reads a CarbonSim section from configuration (appsettings.json, an environment variable, or
a launch profile). The keys a trainer cares about:

| Key | What it does |
|---|---|
| ConnectionString | The SQLite file the host keeps its accounts and saved exercises in. |
| ScenarioFile | The scenario the console offers to build an exercise from. The default, scenarios/vietnam-2024.json, is copied into every build, so it needs no setting. |
| RegistrationPin | The PIN a player must quote to register. Empty closes registration. |
| AdminEmail / AdminPassword | The bootstrap trainer account the host creates at boot. Leave empty and there is no way into the console. |
| EmailSender | Log writes reset codes to the log; InMemory keeps them in the process. |
| DisplayCurrency | USD (the engine's own unit, what the deck quotes) or VND. |
| VndPerUsd | How many dong one internal unit is worth when DisplayCurrency is VND. |
| StartDemoSimulation | Development only: starts the configured scenario at boot so the host has a live run to look at. Leave it off in the room. |

A training deployment that shows money in dong sets, for example:

    "CarbonSim": {
      "RegistrationPin": "<the room PIN>",
      "AdminEmail": "trainer@example.com",
      "AdminPassword": "<a password the trainer knows>",
      "DisplayCurrency": "VND",
      "VndPerUsd": 25000
    }

The engine keeps every amount in one internal unit and only the screens convert, both ways: with VND
on screen, players read every price and total in dong and type bid, order and offer prices in dong
too, and each price box names its currency. An export keeps the internal unit so a spreadsheet does
not have to guess. When you explain the collar from the deck, give it in the currency on screen
(100 USD is 2,500,000 dong at 25,000 to the dollar).

An exercise may also name its own currency on **New exercise** (**Three-letter currency code**, **Currency sign**,
**Conversion rate**), which then replaces the host's for that exercise alone: every screen of that run
writes and reads money in it, and a run beside it on the same host keeps the host's currency. The
rate is how much of that currency one unit of the scenario's amounts is worth; leave it empty when the
scenario is already written in that currency. An empty code leaves the currency to the host, as
before.

### 2.2 Build the exercise

1. Start the host with `powershell -File scripts/run-demo.ps1` (docs/deployment.md, section 2). The
   banner prints the trainer sign-in and the room PIN. Sign in with the trainer account.
2. Open **New exercise** (/admin/setup). The screen loads the configured scenario into an editable
   draft: the exercise name and seed, the rules (cap, reduction rate, free allocation share, offset
   limit, banking limit, penalty, collar, auctions per year, year length, auction window, volatility
   band, interest), the AI difficulty, the companies, the sectors and their abatement menus, and the
   growth band per sector.
   - **AI difficulty** (Easy, Normal or Hard) sets how sharp every bot plays, including a bot that
     takes over a unit later through an AutoTrade switch. A scenario that does not name one plays at
     Normal.
   - **Surrender automatically at the year end** is on by default. Turn it off for a manual
     exercise: each human company then sets on its Surrender and banking screen how many allowances
     and offsets it surrenders, and the year end surrenders exactly that. A company that sets
     nothing surrenders nothing and pays the penalty, which is the point of the exercise. AI
     companies always surrender for themselves.
   - **Bank every unused allowance** lifts the banking limit, so nothing is forfeited at the year
     end.
   - **Pause the clock after each auction** stops the clock at every auction close. Give it a number
     of seconds in **Resume by itself after each auction pause** and the clock starts again on its
     own; 0 leaves it to you. While a pause is counting down, the console shows the seconds left and
     a button to call the resume off.
   - Each sector has its own **Free allocation for this sector** box. Leave it empty and the sector
     takes the system's free allocation share; give it a figure to shelter one sector (say 100%)
     while another buys more at auction. What a sector is not given goes into the auctions.
   - **Scenario file** at the top: **Download the setup** saves the screen as it stands as a scenario
     file (scenario.json), which builds the same exercise when uploaded again or used as the host's
     configured scenario. **Upload a scenario file** fills the screen from a file. The engine reads
     the file first; a file it would not build from (or one over 1 MB) is refused with every problem
     listed and the screen stays as it was.
   - **Companies** lists every company with its name, sector, who runs it (Player or AI), starting
     capital and credit limit, all editable. **Move to sector** moves a company and its units to
     another sector. **Delete** takes a company off; **Add company** adds one in the first sector, run
     by a player, with the first company's capital and credit limit. Give it at least one unit. To give the whole room the same budget, type a capital and/or a credit limit above
     the table and press **Give every company these figures**; a box left empty changes nothing.
     **Credit limit factor** sizes every company's credit limit as that multiple of what its units
     earn in a normal year (2 gives a company earning 500,000 a year a limit of 1,000,000); the
     original names no base for the factor, so a year's operating profit is our assumption.
   - **Unlimited budget** lifts every credit limit and charges no interest on borrowing; the
     players' top bar then reads "Unlimited" for the overdraft.
   - **Cap reduction by the last year** is the original's way of stating the cap: type the
     reduction the last year should reach (19% over three years) and the yearly rate beside it is
     worked out (10% a year). **Cap falls in a straight line** takes the same tonnes off every year
     instead of the same share of what is left; the rate follows the target when you switch it.
   - **Free allocation share year by year** phases free allocation out: one percentage per year,
     separated by ";" (90; 85; 80). Empty keeps the one share every year.
   - **Share of later vintages sold each year** is the schedule of sales by vintage: next year's
     share first, separated by ";" (20; 10 sells 20% of next year's auction volume and 10% of the
     year after's in each year's auctions). Empty keeps the single forward share above it. The AI
     bids only on the current vintage, so forward lots are for the players.
   - **Bank unused allowances automatically** is on by default. Off, a company surrendering by hand
     banks only the amount it types in the bank box; whatever is left is forfeited. AI companies
     still bank for themselves.
   - **Penalty as a multiple of the average allowance price**, **Market order price limit** and
     **Emission variation (either way)** set the three optional rules a scenario file could already
     name; left empty they are off (the market order limit then follows the volatility band).
   - Each sector may also take an **Intensity benchmark** (tonnes CO2e per unit of normal profit):
     set, each of its units is given the benchmark times its normal operating profit free, instead of
     the sector's share of the cap, and **Yearly change in the benchmark** moves it each year
     (negative tightens it). The hint beside the box gives the sector's intensity today, the scale to
     set it on. A benchmark that hands out more than the cap leaves nothing to auction. Empty
     allocates by share, as before.
   - **Share of companies run by AI** hands that share of a sector's companies to the bots, the last
     ones in the company list first (rounded to the nearest company); the company table follows it
     and its owner boxes for that sector are locked. **AI difficulty in this sector** sets how that
     sector's bots play, a unit switched to AutoTrade later included; empty plays at the exercise's
     AI difficulty. Both empty keep each company's own owner, as before.
   - Each sector may also take its own **Emission variation**; empty takes the system's. **Add
     sector** creates a sector with no share of the cap, a 0% growth band and no projects: give it a
     share (the shares must add up to 100%) and at least one abatement option before creating.
   - **Units** lists every company's units: name, baseline emissions and normal operating profit,
     editable, with **Delete unit** and **Add unit** (choose the company, type the name, then fill the
     emissions in its row). **Most it may abate (% of emissions)** caps the tonnes a unit's projects
     may remove in a year (empty is 100%, the old rule); a project bought past the cap still costs its
     capital but removes no more. **May buy an expired project again** lets a unit buy a project
     again once the earlier one has run its life; off, a project is bought once. **Own projects**
     opens the unit's own abatement menu, offered beside its sector's (reduction as a fraction of the
     unit's baseline; a code may not repeat one of the sector's). The AI never buys a project twice.
3. Set the seed. The same seed reproduces the same AI behaviour, so pick a fresh one per room and
   write it down.
4. Check **Let players claim a company** and set the **Access PIN** for the room. Save the
   registration settings.
5. Press **Create the exercise**. The engine validates the whole draft and reports every problem at
   once; fix them and press again. The exercise is created in the waiting-to-start state.
6. Open it from the exercise list. The console shows the clock, the controls, and the parameters
   read-only. The roster is fixed when the exercise is built, and the sectors' abatement menus can be
   added to or changed from the abatement page (section 4); the cap,
   its reduction, the free share, the growth bands and the offset supply of the years not yet
   granted can be changed from the modifications page (section 4).

The console's run header also shows the virtual date in the year (a quarter per auction section),
the same date the players read on their top bar.

### 2.3 Rehearse the room

Before the teams arrive, start the exercise, let one auction clear, then close the year and open the
next. That proves the clock, the auction and the reports work on the machine in front of you. Then
end the exercise or delete it and build the real one from the same seed.

Also open the player screens once in each language (the Tiếng Việt / English switch in the top bar).
Vietnamese is complete; the figures are grouped and the decimal separator is a comma, and the bid
and order boxes accept numbers written the Vietnamese way.

### 2.4 Two more rules on the setup screen: offset carry-over and the government reserve

Both rules are off by default, so an exercise built without touching them plays exactly as before.
Both are set on **New exercise** (Bài tập mới) only. They cannot be changed once the exercise is
created: **End-of-year system modifications** does not offer them, and the console's **Rules of the
exercise** (Quy định của bài tập) panel on the Controls page does not list them. Players see them on
**System info** (Thông tin hệ thống): the reserve line always (0.0% by default), the carry-over line
only when a limit is set.

| Setting on New exercise | Vietnamese label | Default | Where it sits |
|---|---|---|---|
| **Offsets kept for next year (share of obligation)** | Tín chỉ bù trừ được giữ sang năm sau (tỷ lệ nghĩa vụ) | Empty: no limit | Directly under **Offset usage limit**, above **Banking limit** |
| **Government reserve kept out of the auctions (share)** | Dự trữ chính phủ không đưa ra đấu giá (tỷ lệ) | 0% | Directly above **Government reserve re-offered at auction (share)** |

Type either one as a percentage: 5 and 5% both mean five per cent. A downloaded scenario file
carries them as `offsetCarryOverLimit` and `governmentReservePercent`, as shares (0.05 is 5%).

**Offsets kept for next year.** At each year end, after the surrender, a company keeps at most this
share of its year's obligation in offsets. Any offsets above that are taken away. Leave the box empty
and every unused offset carries over, which was the only behaviour before. A company with no
obligation that year keeps all its offsets. AI companies are bound by the limit too.

A worked example from a check run: a company owed 2,550,258 t, held 2,051,005 offsets, and played
with a 10% offset usage limit and a 5% carry-over limit. The year end surrendered 255,026 offsets
(10% of the obligation), kept 127,513 (5%) and took the other 1,668,466 away.

Tell the room about this rule before the first year end. No screen warns a team beforehand, and no
screen reports the loss afterwards. **Surrender and banking** shows the offsets a team may
surrender, but not how many it will lose. After the year end, its **Forfeited** (Bị thu hồi) line
counts allowances only, so the lost offsets are not in it (in the check run it read 0). The only sign
is the offset holding on **Company management** (Quản lý công ty), which drops at the year end.

**Government reserve kept out of the auctions.** When the auctions are laid out, the government
holds back this share of each year's auction volume. That volume goes into the government reserve
instead of into the auction lots. It is only ever sold if **Government reserve re-offered at
auction** is above 0%, which offers that share of the reserve again in a later auction. The shipped scenario
re-offers 0%, so with that scenario a reserve share simply means fewer allowances for sale each year.
The free allocation is not affected. The same share also applies when you change later years from
**Changes to the years still to come**. To see the effect, look at the **Government reserve** (Dự trữ
của chính phủ) table on **System info**. In the check run with a 10% reserve, the vintage not yet
auctioned showed 3,348,193 held out of 33,481,926 issued: exactly 10%. Once a vintage has been
auctioned, its held figure also includes whatever the auctions did not sell.

## 3. The two-day agenda

The shape below follows the deck: an hour of training, then a short practice run on day one, and a
fuller run with shocks and discussion on day two. Every virtual-year step is the same cycle of
abatement, four auctions, exchange trading, OTC, and a short debrief.

### Day 1 — learn the mechanics

| Time | Session | Console |
|---|---|---|
| 08:30 | Registration and sign-in | Registration open with the room PIN; watch teams claim companies on the exercise list. |
| 09:00 | Training hour: cap, allowance, offset, abatement, auction, exchange, OTC, compliance | No console action. Walk the player screens with a projector: dashboard, abatement, auction, exchange, OTC. |
| 10:00 | Practice year 1 (20 min) | **Start the year**. Let the first auction open and clear, then **Halt trading** with a short warning and **Close the year**. Debrief the leaderboard and the system report. |
| 10:25 | Practice year 2 (20 min) | **Open the next year**. Let the year run; point at prices moving and at the long/short bars. Close the year. |
| 10:50 | Practice year 3 (20 min) | **Open the next year**, then **End the exercise** at the close. |
| 11:15 | Debrief and questions | Reports and CSV. |

### Day 2 — run it for real

| Time | Session | Console |
|---|---|---|
| 08:30 | Recap and setup | A fresh exercise on a new seed, registration open. |
| 09:00 | Year 1 (30 min) | **Start the year**. Pause once to let the room read the auction result. Close the year. |
| 09:35 | Year 2 (20 min) | **Open the next year**. Use an **end-of-year modification** to cut or raise one company's emissions, or **Hand out offsets** to a company, and watch the price react. |
| 10:00 | Year 3 (20 min) | **Open the next year**. **Fine a unit** for a rule breach if you want the room to see a penalty land. |
| 10:25 | Year 4 and survey (20 min) | **Open the next year**, run it, close it, then **End the exercise** and take the survey. |
| 11:00 | Wrap up and awards | Leaderboard, system report, price report; export the CSVs. |

### Each virtual year, in order

1. **Abatement.** Teams open the abatement screen, read the MACC, and implement projects. An
   implemented project builds for its implementation time, counted from the day it is bought (some
   take a quarter of a year, so they cut emissions in the year they are bought), and then reduces
   emissions for its life; it cannot be undone.
2. **Auctions one to four.** The auction window opens at the start of each section. Teams bid a
   volume and a price inside the collar for this year's vintage or next year's, see their bids
   listed, and can cancel one while the window is open; all winners pay the same clearing price. An
   alert on every screen gives the result when the auction closes.
3. **Exchange.** Anytime while the clock runs, teams place market, limit and stop-loss orders, with
   partial fills, immediate-or-cancel or all-or-none (section 5.1), inside a volatility band around the exchange's own last
   price (anchored on the auction floor before the first trade). The price chart draws one candle
   per virtual month.
4. **OTC.** A team can send an offer to sell to one or more named companies; the first to accept
   takes the whole offer (section 5.1).
5. **Debrief.** Halt with a warning, close the year, and read the leaderboard and the system report
   before opening the next year.

## 4. Driving the clock and the market

The clock, the halt and the market switches are on the Controls page (/admin/run/{id}). The console's menu has a page for each other function: **Message to players** (with the messaging switch), **Fine a unit**, **Hand out offsets**, **Add abatement for a unit** (with the sector project form), **End-of-year modification**, **End-of-year system modifications** (with the changes to the years still to come and the collar) and **Automatic trading**.

Outside any run, the menu's **Server** page (/admin/server) is a read-only check on the host: whether the database answers, the build version, the database size and the last log lines. Use it before a session or when a screen misbehaves; the build version there is the one a tester's report quotes.

- **Start the year** / **Open the next year** — begins the year and grants its free allocation.
- **Pause the clock** / **Let the clock run** — freezes and resumes the year; nothing is lost.
- **Set the clock** — on a paused (or halted) clock, pick a month and a day and the clock moves to
  that virtual date of the live year and stays paused. Moving it on past an auction window closes
  and clears that auction when the clock runs again; it cannot go back before an auction that has
  already cleared, and a running clock or a year that has used its time is not moved (the console
  says to pause first).
- **Halt trading** — stops trading. Put a number of seconds in **Warn seconds before halting** and
  every player's screen counts down to the halt first; leave it blank and trading halts at once.
  A halt cancels every resting exchange order and every OTC offer still waiting for an answer, and
  hands back what they had set aside, as the original does. Halting is how a year ends: the year has
  to be halted before it can be closed, so the year end surrenders and banks on everything a company
  holds.
- **Close the year** — runs the year-end reconciliation (offsets first up to the limit, then
  allowances by vintage), banks what may be banked, forfeits the rest, applies penalties, and saves
  the run.
- **End the exercise** — available once the last year has been closed.
- **Player messaging** — the on/off switch. Turn it off during a debrief so the room stops typing.
- **Message to players** — your own line into the players' **Messages**, signed "Administrator",
  to everyone or to one company. It goes out even while player messaging is off, so you can quiet
  the room and still talk to it. A line to one company is seen by that company only.
- **Fine a unit** — a cash fine with a reason, for a rule breach you want the room to see.
- **Hand out offsets** — gives a company a volume of offsets on top of the scenario's own supply.
  The shipped scenario hands every unit offsets with its free allocation each year (2% of its
  emissions, and 12% to one company in ten, which then has offsets to sell).
- **Add abatement for a unit** — implements a project on a team's behalf, for a teachable moment.
- **Add or change a sector's abatement project** — choose the sector and a project to change its
  terms (name, reduction, cost and revenue per tonne, build time, lifetime), or **New project** to
  add one under a new code. Every unit of the sector is offered the new terms from now on; a unit
  that has already bought the project keeps it on the terms it bought it on. The change is part of
  the run, so the next save keeps it.
- **End-of-year system modifications** — change the offset usage limit, the banking limit and the
  cash penalty per tonne between years (or during one). The form opens on the rules in force, in per
  cent; the next year end uses the new figures, the room gets a line in **Messages** with them, and a
  save keeps them.
- **Changes to the years still to come** — lists every year whose free allowances have not been
  handed out yet (cap, free share, free allowances, volume to auction, offsets) and changes them:
  the cap from the next such year, the yearly reduction from there, the free share, a sector's
  growth band (both boxes of a row, in per cent) and the offset supply as a share of the plan (50
  halves it). Every box starts empty; an empty box keeps what is in force, so moving the cap does
  not redraw the growth paths. A year already granted keeps what it was given. Those years'
  auctions are laid out again from the new plan, while whatever an earlier auction already sold
  forward stays sold; a change that would leave a year less to auction than it already sold
  forward is refused and nothing moves. The room gets a line in **Messages**, and a save keeps it.
- **End-of-year modification** — writes a change in emissions (negative to cut) into one unit's
  business-as-usual path for a chosen year, so a shock survives a save and reload. It cannot be
  undone or listed separately, so keep a note of what you applied.
- **Automatic trading** — one switch per unit. Turning a human unit on lets the AI run it; turning
  an AI unit off makes it passive. The switch rebuilds the AI fleet, so a bot's progress is dropped
  when you use it.

- **Change the rules** — moves the price collar while the year is running: put the new floor and/or
  ceiling in and apply. The collar bounds the auctions only, as in the original: auction bids the new
  collar cannot hold come off with their money back, while the exchange keeps trading in its own
  band around its own last price, so it moves towards a new floor trade by trade rather than jumping.
  The bots re-value a tonne on the spot and re-quote on their next pass. The room is told rather than
  surprised: the change lands in each unit's **Messages**, and the console shows the last five changes
  with who made them and how many bids the new collar released. The collar, the system
  modifications above, the changes to the years still to come and the market switches below are
  what can move mid-run; a year already granted, the roster and the abatement menus are fixed.
- **Exchange, OTC market and leaderboard switches** — open or close each one inside a running year,
  for an agenda that brings the markets in one at a time. Closing a market cancels every order or
  offer resting in it and hands back what it had set aside; the players' menu drops the entry at
  once. The bots stop trading there too.

### 4.1 The console menu, page by page

Since November 2026 the console's functions are separate pages in the left-hand menu, rather than
cards on one long Controls page. The forms and buttons on them are unchanged. The menu names, in the
order they appear, with the Vietnamese the console shows when it is switched to Tiếng Việt:

| Menu entry | Vietnamese | What is on the page |
|---|---|---|
| Controls | Điều khiển | The clock (start, pause, run, set the clock), the halt, close the year, end the exercise, the three market switches, and the **Rules of the exercise** panel |
| Message to players | Thông báo tới người chơi | Your message to everyone or one company, and the **Player messaging** (Tin nhắn của người chơi) switch |
| Fine a unit | Phạt một đơn vị | The fine form |
| Hand out offsets | Cấp tín chỉ bù trừ | Choose a unit, type a volume |
| Add abatement for a unit | Thêm biện pháp giảm phát thải cho một đơn vị | Buying a project for a team, and **Add or change a sector's abatement project** (Thêm hoặc sửa dự án giảm phát thải của ngành) |
| End-of-year modification | Điều chỉnh cuối năm | A change to one unit's emissions for a chosen year (the shock) |
| End-of-year system modifications | Điều chỉnh hệ thống cuối năm | The offset, banking and penalty rules, **Changes to the years still to come** (Thay đổi cho các năm sắp tới), and **Change the rules** (Thay đổi quy định) for the collar |
| Automatic trading | Tự động giao dịch | One AutoTrade switch per unit |
| Live markets | Thị trường trực tiếp | The trainer's view of the auction and the books |
| Reports | Báo cáo | The reports and CSV exports |
| Surrender status by company | Trạng thái giao nộp theo công ty | Who has set a surrender, obligations and penalties |

Two entries are easy to confuse. **End-of-year modification** is the single-unit emissions shock.
**End-of-year system modifications** holds the rules for the whole system. The run header's
**Messages** (Tin nhắn) link opens **Message to players**.

Each market switch on Controls now says what it will do: **Close the exchange** / **Open the
exchange** (Đóng / Mở sàn giao dịch), **Close the OTC market** / **Open the OTC market** (Đóng / Mở
thị trường OTC), and **Hide the leaderboard** / **Show the leaderboard** (Ẩn / Hiện bảng xếp hạng).

## 5. What to point out on the player screens

- **Dashboard** — finance, compliance, the long/short bar, abatement status, a row for each of the
  team's own auction bids (what it bid, what the lot cleared at, what it won and paid) and its own
  orders and offers with what each traded for (section 5.1). This is the screen to put on the projector at a
  debrief.
- **Abatement** — the MACC shows cost per tonne from left (cheap) to right (dear); the status box
  shows what is building, operating, in profit and complete. The opportunities table reads **over
  the simulation** by default: only the years a project can operate before the last year closes
  count, so the same project looks dearer each year, and one that cannot be finished in time shows
  no cost per tonne and a -100% return. **Over the project lifetime** shows the full-life figures.
  This is the FAQ's teaching point: abate early or not at all. The **Temporarily shut down** box beside it
  takes one of the team's units out of service for the live year: it emits nothing and earns no
  operating profit that year. It cannot be undone, and a year already settled is too late.
- **Allowance auction** — the bid form shows the collar and the capital the bid would commit; the
  vintages this auction are listed, and forward vintages are marked as a forward sale.
- **Exchange market** — the price chart is one candle per virtual year with the auction floor as a
  dashed line; the summary has a row per product, offsets included, with the exchange's bid, last and
  offer and the product's last OTC deal, so the offset discount reads straight off it. The top of the
  book, the last ten trades, and the order form sit beside it. The order form has the original's two
  flags, **Partial fills accepted** (on by default) and **Immediate or cancel**; section 5.1 says what
  each combination does. The top bar's last trade is the
  latest deal in either market, so an OTC deal shows there too.
- **OTC market** — offers waiting for an answer and the team's own offers; the product list says how
  much of each product the team has free to offer. Offers go to other people only: AI units are not
  in the counterparty list, and an offer addressed to one is refused. One offer can go to several
  companies at once (section 5.1).
- **Allowance auction history** — once an auction has cleared, how much of it was filled and how
  many bids it drew (kept back while the auction is open, because the bids are sealed).
- **Company management** — the end-of-year company report: the capital each year opened with, its
  operating profit, abatement result and capital, what the team spent at auction and in the
  secondary markets, what it sold, its penalties, fines and loan interest, and the capital it closed
  with, a column per year.
- **Surrender and banking** — during the year: what the team can surrender (allowances, and
  offsets up to the usage limit), its position against the obligation, and the penalty the year end
  would charge as things stand. In a manual exercise the team sets its surrender here, and may also
  set how many allowances to bank: blank banks everything left up to the banking limit, a number
  banks at most that many, and the rest is forfeited. The screen shows what the year end would bank.
  After the
  year: what was surrendered, banked and forfeited, and the penalty if any. The console's surrender
  status page shows, in a manual exercise, which companies have set a surrender.
- **Leaderboard** — companies in compliance first (a short company cannot win, however cheap), then
  by marginal cost of compliance, so the cheapest compliers are at the top. Each unit is named with
  the player who registered for it. Negative outliers are teams that were paid to abate. The board
  can be read for the whole simulation or for one year, filtered by sector, and shows each company's
  penalties.
- **System info** — the whole system's totals this year and to date, including the government's
  auction revenue and reserve, the offsets issued, and the offsets the scenario makes available over
  the whole run. Optional rules a scenario switches on are listed only when set: a penalty tied to the
  average allowance price (`carbonPenaltyMultiplier`), a separate price limit for market orders
  (`marketOrderVariationLimit`, otherwise the volatility band), and a seeded emission variation
  (`emissionVariationRange`). A free-allocation schedule (`freeAllocationShareByYear`, one share per
  year) shows this year's share. The setup screen edits all four (section 2.2). The offset carry-over
  limit and the government reserve share are covered in section 2.4.

### 5.1 What players see since November 2026

These are the screen changes to walk the room through. Vietnamese labels are in brackets.

**Abatement timeline.** The dashboard's **My abatement progress** (Tiến độ giảm phát thải của tôi)
card and the Abatement page's **Abatement undertaken** (Biện pháp giảm phát thải đã thực hiện) card
now draw the same timeline. Each project the team has bought gets one bar across every year of the
exercise. The bar is grey while the project is **Building** (Đang xây dựng), dark blue while it is
**Operating** (Đang vận hành) and green once it is **In profit** (Đã có lãi). A thin red line marks
today's date in the exercise. Above each bar: a status pill, the project and unit, the year it was
bought, its yearly reduction in tonnes, and its upfront cost. The pill shows the status at the red
line. Use the timeline to show the room that a project bought in year 1 only starts cutting
emissions after its build time.

**How you compare.** On the dashboard, the compliance card has a small bar chart called **How you
compare** (Bạn so với các doanh nghiệp khác). It sets **Your company's cost per tonne to date** (Chi
phí mỗi tấn của doanh nghiệp bạn đến nay) beside the **Leaderboard average cost per tonne** (Chi
phí mỗi tấn bình quân trên bảng xếp hạng), with both numbers under it. The average is a plain mean
over the companies on the board. When you hide the leaderboard, the chart disappears too.

**My trade history is one row per order.** The dashboard's **My trade history** (Lịch sử giao dịch
của tôi) used to list trades. It now lists every exchange order and OTC offer the team made, newest
first, up to 200 rows, including orders that were cancelled or never filled. The columns are: Year,
Channel, Vintage, Offsets, Order type, Buy / sell, Partial fills accepted, Limit or stop price, Target
volume, Cost, Filled, Status and Counterparty. An exchange order's status is **Working** (Đang chờ
khớp), **Part filled, still working** (Đã khớp một phần, vẫn đang chờ), **Filled** (Đã khớp hết) or
**Cancelled** (Đã hủy). An OTC row uses the offer's state. The seller sees every offer it sent; the
buyer sees only offers it accepted. Within one year the exchange orders are listed before the OTC
offers, because neither market records the time of day.

**Exchange market price strip.** The summary table on **Exchange market** now has three groups of
columns for each product:
- **Exchange market**: Best bid, Last trade, Best offer.
- **OTC market**: OTC last trade, and **Top open offer** (Chào giá cao nhất đang mở). The last trade
  is the latest OTC deal in that product, whoever made it, and everyone sees it. The top open offer
  is the highest price among the OTC offers still waiting for an answer that this team sent or was
  sent. Other companies' offers do not count, so two teams can see different figures.
- **Allowance auction**: **Lowest price** (Giá thấp nhất), **Latest price** (Giá gần nhất),
  **Highest price** (Giá cao nhất) and **Average** (Trung bình) of that vintage's auction clearing
  prices so far. An auction lot that sold nothing is not counted. The average is a plain mean of the
  clearing prices, not weighted by volume. Offsets are never auctioned, so their auction cells show "-".

The **Allowance auction** block above the table now shows only the collar: **Auction floor price**
and **Auction ceiling price**. Before November it showed the lowest and highest clearing price once
there had been one.

**All-or-none orders.** The order form's two flags now combine four ways:

| Partial fills accepted | Immediate or cancel | What the order does |
|---|---|---|
| ticked (default) | not ticked | Fills what it can and rests the rest in the book |
| ticked | ticked | Fills what it can now and cancels the rest |
| not ticked | not ticked | **All-or-none**: trades only with one counterparty who can take the whole order in one trade, and waits in the book until one comes. It is never part-filled by smaller orders |
| not ticked | ticked | Fills the whole order at once, from any number of counterparties, or not at all |

Before November, unticking partial fills always meant "now or never". Now it means "wait for one
counterparty big enough", unless immediate-or-cancel is ticked too. A **Market** order or a
triggered **Stop loss** that is all-or-none is cancelled if no single counterparty can fill it.
The screen then only says "Order sent."; the team finds **Cancelled** in **My trade history**.
In the trade history's **Partial fills accepted** column, all-or-none and fill-or-kill orders both
read **No**. The bots never place all-or-none orders.

**One OTC offer to several partners.** On **OTC market**, the **Counterparty unit** list (Đơn vị
giao dịch) now takes more than one unit. Hold Ctrl (Cmd on a Mac) and click to add units. The first
partner in the list is suggested once. **Send offer** is greyed out while no unit is chosen. Each
partner gets its own copy of the offer, but the allowances or offsets are set aside only once. The
first partner to **Accept** (Chấp nhận) takes the whole offer, and every other copy still waiting changes to **Taken by
another buyer** (Đã được bên mua khác nhận). A partner who presses **Reject** (Từ chối) turns down only its
own copy; the others stay open. **Withdraw offer** (Rút chào bán) on any copy withdraws every copy.
The seller's **My offers** (Chào hàng của tôi) lists each copy on its own row. A partner also has
a new card, **Offers made to you** (Chào bán gửi đến bạn). It lists the offers sent to that team
that are no longer waiting, and how each ended: **Accepted** (Đã chấp nhận), **Declined** (Đã từ
chối), **Withdrawn** (Đã rút) or **Taken by another buyer**. Offers still waiting stay in **Offers
waiting for my answer** (Chào hàng chờ tôi trả lời). The card appears once one offer to the team
has ended.

**Still open, so do not promise them to the room:**
- No screen shows offsets that the carry-over limit will remove or has removed (section 2.4).
- The carry-over limit and the government reserve share are set before the exercise only.
- The bots never send all-or-none orders or offers to several partners. OTC offers go to people
  only, as before.
- The auction **Average** is a plain mean of clearing prices, not weighted by volume.
- **Top open offer** reads only the OTC offers the team is part of, so it is not a market-wide
  price.

## 6. Reports and CSV

The **Live markets** page (/admin/run/{id}/markets) is the trainer's view of the markets as they
trade: the auction of the current quarter, lot by lot, with how many bids it has drawn, from how many
companies, for how many tonnes and at what best price, then its clearing price; and every exchange
book with its best bid and offer, last trade, resting orders and this year's trades.

The **Reports** page (/admin/run/{id}/reports) renders five reports, each with an **Export as CSV**
link, plus a chart of the yearly average price in each channel, the end-of-year report of any company
you pick, and the leaderboard by year and sector. The same files are available directly:

| Report | Path |
|---|---|
| System totals | /api/admin/runs/{id}/reports/system.csv |
| Companies | /api/admin/runs/{id}/reports/companies.csv |
| Units | /api/admin/runs/{id}/reports/units.csv |
| Prices by year | /api/admin/runs/{id}/reports/prices.csv |
| Leaderboard | /api/admin/runs/{id}/reports/leaderboard.csv |

The CSV is behind the trainer account and writes numbers without grouping, in the engine's internal
unit, so a spreadsheet reads them as numbers. The surrender status page
(/admin/run/{id}/surrender) lists each company's obligation and penalty for the projector.

## 7. Recovery

- **A run that is under way lives in memory.** The host saves it when the exercise is created and at
  each year end, so a crash loses the current year and nothing before it; that year is played again
  after the reload. The saved copy appears under **Saved
  exercises**; press **Load** to bring it back with its own clock, markets and bots. The live and
  saved copies of the same exercise are the same id, so loading a saved run that is still live is
  refused rather than overwriting it.
- **Restarting the host** keeps the database (accounts, claimed companies, saved runs) and loses the
  in-memory live runs. Start the host, sign in, load the saved exercise, and resume from the year it
  was saved at. Notices for an auction that was open at the crash are in-memory only, so that one
  auction's opening or closing notice may be re-sent once after a reload; the auction itself is
  intact.
- **Registration problems.** If a team cannot register, check the room PIN on **New exercise**, that
  registration is still open, and that the company they want has not been claimed already. A
  password reset code goes wherever EmailSender sends it.
- **A company with no player.** Any company not claimed stays an AI company and keeps trading.
- **A run that will not start a year.** A year can only start from waiting-to-start or year-ended;
  pause, halt or close the year first. Creating a second exercise on a seed already under way is
  refused, so change the seed.
- **Wrong currency on screen.** If the exercise names no currency, the display currency is host
  configuration; restart the host with DisplayCurrency set as intended. If the exercise names one
  (System info then lists it), that is what its screens show. The engine's numbers never changed.

## 8. Fidelity: what this clone promises, and what it does not

The clone is behaviourally faithful within envelopes taken from what the original was observed doing
(set 2026-10-23), not numerically identical to it; reports/2026-10-21-fidelity-match.md checks every
rule and screen against the sources. On the seeded three-year run of the shipped scenario the auction
averages 100.00, 154.17 and 157.22 (year 1 clears at the floor; the original's own demo year 1
averaged 123.55), 717 of 726 company-years comply (nobody is penalised in year 1; 9 units end
year 3 short; the run has every company automated), later vintages price above earlier ones, abatement takes 0.71% of the cap off year
one, offsets surrendered are 2.99% of the cap, offsets trade at a 9.5% discount to same-year
allowances on the exchange, and a mid-run collar shock moves the market inside one virtual month.
The **leaderboard spread** runs from -31.32 to 28.82 per tonne, inside the lecture's +/-40 (it ran
from -109.81 to 44.29 until the scenario was re-authored on 2026-11-04; the sweep is in
reports/fidelity/e6-leaderboard-spread.md). The scenario's BAU growth band is 1.5-3.5% a year, not
the 2-6% the trainer deck quotes: the wider band put the year-3 price, and with it the short
companies' cost, above the spread. If you set 2-6% on the setup screen, expect dearer later years
and a wider leaderboard. Treat the price path and the leaderboard as directionally right, and do not
present a specific number as the original's.

These figures are the ones in tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md, which the
suite asserts on every run: if a change moves the seeded run, that file changes and the build says
so. Read the numbers there rather than trusting this paragraph.

