# Tester guide - the internal CarbonSim demo

You are testing our clone of a carbon-market training game. Each player runs a company that emits
CO2 and has to cover its emissions each virtual year with allowances (bought at auction, on the
exchange or from another company) or by cutting emissions. Around 200 AI companies trade alongside
you. One person, the trainer, runs the clock from a console.

We want to know where the game breaks, where a screen confused you, and where a number looks
wrong. Read section 6 before you file anything: some behaviour that looks odd is deliberate.

## 1. Getting in

The trainer sends you three things: the address, the registration PIN, and the time the session
starts.

1. Open the address in Chrome, Edge or Firefox. A phone works, but a laptop is easier.
2. Under **Register and claim a company**, enter your email, a display name, a password and the
   PIN. Pick a company from the list. Each company can be claimed once, and an account keeps its
   company for good.
3. You land on the waiting screen. Once the trainer has created the exercise, a button takes you
   into it.

The switch at the top of every page changes the language between English and Tiếng Việt. Try both
if you read Vietnamese.

## 2. How a year runs

A virtual year lasts about 20 minutes of real time (the trainer can shorten it). It has four
sections, one quarter of the virtual calendar each. Each section opens with a sealed-bid auction
window. The top bar shows the virtual date; the progress strip under it shows the year, the auction
and the countdowns, and counts down to a halt when the trainer gives warning. At the end of the year the trainer halts trading
and closes the year. That is when your company surrenders allowances against its emissions, and
any shortfall is charged a penalty.

The top bar is the summary to watch: cash, your position (long means you hold more than you will
emit, short means you need more), and the best bid, offer and last price.

## 3. A ten-minute tour

| Screen | What to look at |
|---|---|
| Dashboard | Your finance and compliance, the long/short bar, your own auction bids and trades |
| Company management, Unit information | What you own and what each unit emits |
| Abatement | The cost curve: projects that cut emissions, cheapest first, with their cost per tonne over the simulation or over the project's life |
| Allowance auction | Bid a volume and a price for a vintage while the window is open |
| Exchange market | The price chart, the top of the book, and the order form |
| OTC market | Offer allowances to a named company, and accept or reject offers sent to you |
| Surrender and banking | What you can hand in at year end, the penalty you are heading for, and what carries over |
| System info, Leaderboard | Market-wide totals, and how your cost of compliance ranks |
| Messages | The room's chat and notices from the trainer |

## 4. Things to try as a player

Work through these over the session. Note anything that surprised you.

- [ ] Read your position on the top bar before the first auction, then again after it.
- [ ] Place an auction bid while the window is open. Place another after it has closed (it should be refused, with a reason).
- [ ] After an auction clears, find what you won and what you paid.
- [ ] Put a limit order on the exchange that rests in the book. Cancel it.
- [ ] Put an order on the exchange that fills, and find the trade in your history.
- [ ] Send an OTC offer to another player's company and have them accept or reject it.
- [ ] Implement an abatement project and watch it move from building to operating over the years.
- [ ] Check the surrender screen just before the year closes and again just after.
- [ ] In a manual-surrender exercise, set a surrender smaller than your obligation and check that the estimated penalty is what the year end charges.
- [ ] In a manual-surrender exercise, set a bank amount below what you have left and check after the year end that the rest was forfeited.
- [ ] On the Abatement screen, shut a unit down for the year, then check its operating profit for that year on Company management.
- [ ] Open the OTC counterparty list and check that no AI unit is in it.
- [ ] On the Abatement screen, switch between the simulation and lifetime views and compare a project's cost per tonne.
- [ ] Place an exchange order with Immediate or cancel ticked against a thin book, and check that what did not fill is not left resting.
- [ ] Untick partial fills, place an order the book cannot fill whole, and check that it rests until a single counterparty takes it (tick Immediate or cancel as well and it should be killed instead).
- [ ] Send one OTC offer to two companies; have one accept, then check that the other sees it under "Offers I missed".
- [ ] After the first year closes, read your company's end-of-year report on Company management and check that the lines add up to the change in capital.
- [ ] On the Leaderboard, switch to Year 1 and filter by your sector.
- [ ] Switch to Tiếng Việt and type a price the Vietnamese way (for example 120,25).
- [ ] Open the game on a phone and see whether any screen is unusable.

## 5. If you are the trainer

Sign in with the trainer account the operator gives you, then open the console at /admin.

1. **New exercise.** Check the rules. For a one-hour session set the year length to 10 minutes.
   Pick a seed and write it down, then press **Create the exercise**.
2. Open the exercise and press **Start the year**. Let the room work through the auctions.
3. Try the controls: **Pause the clock**, **Let the clock run**, send a fine, disburse offsets to a
   unit, and move the price collar on the "Change the rules" card. Check that the players see each
   one.
4. Pause the clock, set it to October 1 with **Set the clock**, and let it run: the auctions you
   skipped close and clear at once. With the clock running, the console asks you to pause first.
5. On **Changes to the years still to come**, type a lower cap and a free share, apply, and check
   the table of later years, the room's **Messages** line, and that this year's allocation did not
   move. A free share of 100% after forward lots were sold is refused with a message.
6. On **New exercise**, type a 19% reduction by the last year and watch the yearly rate (10%); tick
   the straight-line path and it becomes 9.5%. Turn **Bank unused allowances automatically** off in
   a manual exercise and check that a company that leaves the bank box empty banks nothing.
7. On **New exercise**, add a company, move it to another sector, set it to AI and give it a unit
   with **Add unit**; delete a unit; open a unit's **Own projects** and add one. Press **Download the
   setup**, change something, then upload the downloaded file: the screen goes back to what was
   downloaded. Upload a file that is not a scenario and check that its problems are listed.
8. On the console menu's **Add abatement for a unit** page, change a sector project's cost with **Add or change a sector's abatement
   project** and check on a player's Abatement screen that the new price shows for a unit that had
   not bought it, while a unit that had keeps its project as it was.
9. At the end of the year press **Halt trading**, then **Close the year**, then **Open the next
   year**.
10. On the reports page, open each report and download its CSV.
11. Batch G: on **New exercise**, set a sector **Intensity target** with unit **Yearly output**s
    and check the player dashboard's carbon intensity card and the System info sector column; set
    **Share run by bots** to 50 and press **Apply to draft**, then check the first half of the
    sector's companies are AI; set **Currency code** and sign and check the money figures; open
    **Server** and check health, build, database size, logs and counts; sign in as a player and
    check /admin/server turns you away.

## 6. Known limits (deliberate, please do not file these)

- **Every AI company complies in the seeded run.** All 726 company-years comply with no penalties
  (tests/CarbonSim.Engine.Tests/Golden/fidelity-golden.md). Human players can still end short:
  the cap falls 3% a year while emissions grow, and late in each year the AI companies sell what
  they will not keep, so a short player who waits past the year's last auction finds fewer sellers.
- **The exchange has few sellers.** Most companies are short every year, so only a couple of dozen
  AI companies ever offer allowances. Expect plenty of bids and a thin offer side.
- **A mid-run change never touches a year already granted.** The trainer can move the floor and
  ceiling, change the compliance rules, open or close the markets, and change the cap, free share,
  growth and offset supply of the years still to come; this year's allocation stays as it was given.
- **A restart goes back to the start of the year.** The server saves an exercise when it is created
  and at each year end. If the host goes down mid-year, the trainer loads the exercise back from
  the last year end and that year is played again.
- **AI companies wait for the first auction before quoting.** They first trade 12-20% of the way
  into the year, just after the year's first auction has cleared, so the exchange book is empty
  for the first few minutes.
- **A halt cancels resting orders and OTC offers.** When the trainer halts trading, your open
  orders and unanswered offers are cancelled and what they had set aside comes back to you.

## 7. Reporting a problem

Every page has a line at the bottom like `Build 1.0.0+abc1234   Run 1a2b3c4d   Seed 20240916`.
Copy it into every report. It tells us exactly which code and which run you were on.

File reports as GitHub issues in TukuCorp/csim-copy using the **Demo feedback** template. It asks
for the stamp, the screen, the time and virtual year, what you did, and what you expected. A
screenshot helps. If you cannot use GitHub, send the same fields to the trainer.

## 8. If something goes wrong

- **A red bar at the bottom of the page** means that page lost its link to the server. Press
  Reload. Your company's state is kept on the server, so nothing is lost.
- **"Reconnecting" over the page** means the network dropped. It usually recovers on its own. If it
  does not, reload.
- **You forgot your password.** Use **Forgot your password?** on the sign-in page and press "Send
  me a code". The demo sends no email, so ask the operator for the code (it is in the host log),
  then enter it there with your new password.
- **Everything stopped for everyone.** The host went down. Wait for the operator to restart it and
  the trainer to load the exercise back.

## 9. Before the session (operator's checklist)

Run this once on the demo box, with two or three colleagues, before the real session.

- [ ] Start the host with `powershell -File scripts/run-demo.ps1` (see docs/deployment.md) and open
      the tunnel or LAN address from another machine.
- [ ] Register two players from two different machines, and sign the trainer in from a third.
- [ ] Play all three years with short years (5 minutes), through to the leaderboard and the CSV
      reports.
- [ ] Mid-session, stop the host with Ctrl+C, start it again with `-NoPublish`, load the exercise
      from **Saved exercises**, and carry on.
- [ ] Leave one player's page idle for 10 minutes and check it still updates (tunnels can drop idle
      connections).
- [ ] Copy demo-data/carbonsim.sqlite and demo-data/logs/ into reports/qa/ afterwards, and note what
      went wrong in reports/qa/feedback-08.md.

## 10. Several trading systems

1. Setup, *Trading systems*: add a second system, move one company into it, and confirm the
   *Companies* count under each system follows. Removing a system that still has a company should be
   refused with a message about moving its companies first.
2. Save the exercise and reopen it: both systems should come back, each with its own companies and
   cap, and the console header should offer *Choose system*.
3. Choose each system in turn on Reports and Live markets: the companies, units, cap, reserve and
   books should be that system's only, and the CSV should match the screen.
4. With two systems, disburse offsets naming the issuing system, set that system's
   offsetsFromOtherSystemsLimit above zero, and reconcile a year: the report's "Offsets from other
   systems" row shows what was used, and with the limit at zero nothing from elsewhere is counted.
5. A player signed in for a company in one system should never see another system's companies,
   units, offers or leaderboard rows.

## 11. New in November 2026: screens and rules to check

These checks cover the newer player screens and two new rules. The trainer runbook (sections 2.2,
4.1 and 5.1) explains each one in full. Vietnamese labels are in brackets, so you can check the
Tiếng Việt screens too. The all-or-none and multi-partner basics in section 4 still apply; the
checks below cover what section 4 does not.

### As a player

- [ ] Buy an abatement project. On the dashboard and on the Abatement page, check that it has one
      bar across all the years: grey while **Building**, dark blue once **Operating**, and a red
      line at today's date. The pill beside the name should match the colour at the red line.
- [ ] On the dashboard, find **How you compare** (Bạn so với các doanh nghiệp khác). Check that its two numbers
      match the bars. Ask the trainer to hide the leaderboard: the chart should go.
- [ ] Place an exchange order that rests, then cancel it. Place another that fills. In **My trade
      history** (Lịch sử giao dịch của tôi), check that each order is one row, with its status
      (**Working**, **Part filled, still working**, **Filled**, **Cancelled**) and how much filled.
      In **Partial fills accepted**, an all-or-none and a fill-or-kill order both read **No**.
- [ ] On **Exchange market**, read the summary table: three groups (Exchange market, OTC market,
      Allowance auction). After an auction has cleared, the auction columns for that vintage should
      fill in; the Offsets row's auction columns stay "-". The block above the table should show
      only the floor and ceiling prices.
- [ ] Have another player send an OTC offer to you and a second partner, but not to a third
      player. While it waits, you and the second partner should see its price under **Top open
      offer** (Chào giá cao nhất đang mở) on **Exchange market**; the third player should see "-"
      there and find nothing under **Offers waiting for my answer**
      (Chào hàng chờ tôi trả lời).
- [ ] Have one partner accept. The seller's **My offers** should show that copy as accepted and the
      other as missed (Đã lỡ: đối tác khác đã nhận). The other partner should find it under **Offers I
      missed** (Chào hàng tôi đã lỡ).
- [ ] Send another offer to two partners and have one press **Reject**: the other copy should stay
      open. Then press **Withdraw offer** on one copy: every copy should read withdrawn.

### As the trainer

- [ ] On **New exercise**, check the two new boxes and their defaults: **Offsets a company may
      carry over** is blank, below **Banking limit**; **Share of each year's volume withheld from
      auction** reads 0%, below the re-offer share. Both take plain numbers: tonnes for the first,
      a percentage for the second.
- [ ] Build an exercise with a carry-over limit of 1,000 t and a reserve of 10%. On a player's
      **System info**, check the carry-over line reads 1,000 t and the reserve line reads 10.0%.
      On an exercise built with the defaults, the carry-over line should not appear.
- [ ] In that exercise, hand a player's unit far more offsets than it can use (**Hand out
      offsets**), then halt and close the year. The player's **Messages** should carry a line that
      the year end cancelled the excess; on **Company management** the offset holding should have
      dropped by it. (Illustration: holding 2,500 offsets with a 1,000 t limit keeps 1,000 and
      loses 1,500.)
- [ ] On the same run's **System info**, in the **Government reserve** table, a vintage not yet
      auctioned should show 10% of its issued volume as held. (Illustration: 10% of the shipped
      scenario's year-1 auctionable 35,585,000 t is 3,558,500 t.)
- [ ] Walk the console menu: each entry opens its own page (Controls, Message to players, Fine a
      unit, Hand out offsets, Add abatement for a unit, End-of-year modification, End-of-year
      system modifications, Automatic trading). On Controls, the three market switches should read
      **Close the exchange**, **Close the OTC market** and **Hide the leaderboard**, each naming
      its own market, and change when pressed.
- [ ] Set a sector **Share run by bots** and load the draft: the company table should show the
      first companies as AI-owned at once, before anyone presses Apply.
- [ ] On the console **Server** page, check that configured secrets read `[withheld]` in the log
      lines, that no per-query database chatter (`Executed DbCommand`) appears, and that a PIN set
      from the console is masked there too.

### Known limits (please do not file these)

- **The carry-over loss is announced, not previewed.** **Messages** carries the year-end line, but
  the Surrender screen's **Forfeited** line counts allowances only, and no screen shows the loss
  before it happens.
- **The carry-over limit and the reserve share are setup-only.** They cannot be changed after
  the exercise is created, and the console's **Rules of the exercise** panel does not list them.
- **The bots never use the new options.** They do not place all-or-none orders, and OTC offers
  still go to players only.
- **All-or-none and fill-or-kill look the same in the trade history.** Both read **No** in the
  **Partial fills accepted** column.
- **Each copy of an offer to several partners is its own row** in the seller's **My offers** and
  **My trade history**.
- **Inside one year, exchange orders are listed before OTC offers** in **My trade history**,
  whichever came first, because the game does not record the time of day.
- **The auction Average is a plain mean** of clearing prices, not weighted by volume.
- **Top open offer is private**, not a market-wide price: it reads only the OTC offers the team
  sent or was sent.
