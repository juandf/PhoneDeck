# Jira tasks and the Pomodoro

The **Jira tasks** widget lists your open issues from one or more Jira Cloud sites (for example a work site and a client
site, each with its own account). Tap an issue to make it the task in focus: the **Pomodoro** widget shows it under the
phase, moves it to *In Progress* when a focus step starts on it, and marks it *Done* with two taps on ✓.

## Set up

1. For each Atlassian account, make an API token at <https://id.atlassian.com/manage-profile/security/api-tokens>
   (tokens expire; a year at most).
2. Open the agent's Settings › Connections › Jira, turn on **Connect Jira** and add one row per site: a name for the phone
   (e.g. *Affinity*), the site address (`your-site.atlassian.net`), the account's email and the token.
3. Optional: a JQL per site. Empty means
   `assignee = currentUser() AND statusCategory != Done ORDER BY priority ASC, updated DESC`.
4. Add the **Jira tasks** widget (Web & data) and a **Pomodoro** to a page. The Pomodoro's option *Show the Jira task in
   focus and move it to in progress* is on by default.

## What goes where

- The agent searches each site every two minutes while Jira is on and an enabled page has a Jira tasks widget
  (`GET /rest/api/3/search/jql`, at most 50 issues per site). ↻ on the widget asks for a search now.
- The phone gets only the site names and colours, and for each issue its key, summary, status, priority, type, project
  and last update. Addresses, emails and tokens stay on the computer; tokens go only to their own site (no redirects)
  and are write-only in Settings. A stored token is kept on save only for the same site id, address and email.
- The only write is a status change for an issue in the agent's list (`/api/jira/transition?site=…&key=…&to=progress|done`):
  the agent uses the first transition of the issue's workflow that leads to that status category. No worklogs are
  written.
