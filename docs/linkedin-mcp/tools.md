# LinkedIn MCP - Tools (Runtime Discovery)

> Gerado via `tools/list` real (MCP Inspector CLI) em 2026-08-12, contra o container `linkedin-mcp` (imagem `stickerdaniel/linkedin-mcp-server:latest`), transporte Streamable HTTP em `http://127.0.0.1:8080/mcp`.

Total de tools expostas: **19**

> Nota: `outputSchema` é genérico (`{"type":"object","additionalProperties":true}`) para TODAS as tools — o servidor não declara um schema de saída estruturado. Os formatos reais de retorno foram descobertos por chamadas de exemplo (ver `search-posts-example.json`, `search-jobs-example.json`, `job-details-example.json`).

## `get_person_profile`

**Título:** Get Person Profile
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** person, scraping

**Descrição:**

> Get a specific person's LinkedIn profile.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `linkedin_username` | `string` | sim | `—` | LinkedIn username (e.g., "stickerdaniel", "williamhgates") |
| `sections` | `string | null` | não | `None` | Comma-separated list of extra sections to scrape. The main profile page is always included. Available sections: experience, education, interests, honors, languages, certifications, skills, projects, contact_info, posts Examples: "experience,education", "contact_info", "skills,projects", "honors,lang… |
| `max_scrolls` | `integer | null (min=1, max=50)` | não | `None` | Maximum pagination attempts per section to load more content. On detail sections (experience, certifications, skills, etc.) this is the max number of "Show more" button clicks. On activity/posts it is the max scroll-to-bottom iterations. Applies to all sections in this call. Default (None) uses 5 fo… |

## `search_people`

**Título:** Search People
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** person, search

**Descrição:**

> Search for people on LinkedIn.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `keywords` | `string` | sim | `—` | Search keywords (e.g., "software engineer", "recruiter at Google") |
| `location` | `string | null` | não | `None` | Optional location filter (e.g., "New York", "Remote") |
| `network` | `array | null` | não | `None` | Optional connection-degree filter. Each element is one of "F" (1st-degree), "S" (2nd-degree), "O" (3rd-degree and beyond). Example: ["F"] to only return 1st-degree connections. |
| `current_company` | `string | null` | não | `None` | Optional current-employer filter. LinkedIn's currentCompany facet only filters on the numeric company URN id (e.g. "1115" for SAP); plain company names are accepted by the URL but ignored by LinkedIn and return the unfiltered result set. Look up a company's URN via get_company_profile -- it is expos… |

## `connect_with_person`

**Título:** Connect With Person
**Read-only:** não
**Destrutiva:** sim
**Open world (efeitos externos):** sim
**Tags:** actions, person

**Descrição:**

> Send a LinkedIn connection request or accept an incoming one.

The tool is annotated with destructiveHint so MCP clients will
prompt for user confirmation before execution.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `linkedin_username` | `string` | sim | `—` | LinkedIn username (e.g., "stickerdaniel", "williamhgates") |
| `note` | `string | null` | não | `None` | Optional note to include with the invitation |

## `get_sidebar_profiles`

**Título:** Get Sidebar Profiles
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** person, scraping

**Descrição:**

> Get profile links from sidebar recommendation sections on a LinkedIn profile page.

Extracts profiles from "More profiles for you", "Explore premium profiles",
and "People you may know" sidebar sections. Follows "Show all" links to
return the full list from each section. Sections that redirect to
linkedin.com/premium are skipped.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `linkedin_username` | `string` | sim | `—` | LinkedIn username of the profile page to scrape (e.g., "stickerdaniel", "williamhgates") |

## `get_my_profile`

**Título:** Get My Profile
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** person, scraping

**Descrição:**

> Get the authenticated user's own LinkedIn profile.

Navigates to /in/me/ and resolves the redirect to obtain the real
username before scraping, so the url field in the result is the actual
profile URL (e.g. linkedin.com/in/johndoe/) rather than /in/me/.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `sections` | `string | null` | não | `None` | Comma-separated list of extra sections to scrape. The main profile page is always included. Available sections: experience, education, interests, honors, languages, certifications, skills, projects, contact_info, posts Examples: "experience,education", "contact_info", "skills,projects" Default (None… |
| `max_scrolls` | `integer | null (min=1, max=50)` | não | `None` | Maximum pagination attempts per section (same as get_person_profile). |

## `get_company_profile`

**Título:** Get Company Profile
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** company, scraping

**Descrição:**

> Get a specific company's LinkedIn profile.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `company_name` | `string` | sim | `—` | LinkedIn company name (e.g., "docker", "anthropic", "microsoft") |
| `sections` | `string | null` | não | `None` | Comma-separated list of extra sections to scrape. The about page is always included. Available sections: posts, jobs Examples: "posts", "posts,jobs" Default (None) scrapes only the about page. |

## `get_company_posts`

**Título:** Get Company Posts
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** company, scraping

**Descrição:**

> Get recent posts from a company's LinkedIn feed.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `company_name` | `string` | sim | `—` | LinkedIn company name (e.g., "docker", "anthropic", "microsoft") |

## `search_companies`

**Título:** Search Companies
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** company, search

**Descrição:**

> Search for companies on LinkedIn.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `keywords` | `string` | sim | `—` | Search keywords (e.g., "fintech", "anthropic", "electric vehicles") |

## `get_company_employees`

**Título:** Get Company Employees
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** company, scraping

**Descrição:**

> List employees at a company from the LinkedIn /people/ page, including
the demographics aggregate that this view exposes: where employees
live, where they studied, and a function breakdown (Engineering, Sales,
Operations, etc.). The demographics are unique to this tool.

For filtered search by network degree (1st/2nd/3rd) or location, prefer
search_people with current_company set to the company URN id. That path
also returns more result pages than the /people/ tab.

The optional keywords filter narrows results by name, title, or skill.

company_name must be the exact LinkedIn URL slug (the path segment after
/company/), not the display name. LinkedIn assigns unique slugs and the
display name often does not match. For example, the AI lab Anthropic
lives at /company/anthropicresearch/, not /company/anthropic/. If you
are unsure of the slug, call search_companies first and pick the slug
from the returned references.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `company_name` | `string` | sim | `—` | LinkedIn company URL slug (e.g., "docker", "anthropicresearch", "microsoft") |
| `keywords` | `string | null` | não | `None` | Optional filter by name, job title, or skill (e.g., "engineer", "sales") |

## `get_job_details`

**Título:** Get Job Details
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** job, scraping

**Descrição:**

> Get job details for a specific job posting on LinkedIn.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `job_id` | `string` | sim | `—` | LinkedIn job ID (e.g., "4252026496", "3856789012") |

## `search_jobs`

**Título:** Search Jobs
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** job, search

**Descrição:**

> Search for jobs on LinkedIn.

Returns job_ids that can be passed to get_job_details for full info.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `keywords` | `string` | sim | `—` | Search keywords (e.g., "software engineer", "data scientist") |
| `location` | `string | null` | não | `None` | Optional location filter (e.g., "San Francisco", "Remote") |
| `max_pages` | `integer (min=1, max=10)` | não | `3` | Maximum number of result pages to load (1-10, default 3) |
| `date_posted` | `string | null` | não | `None` | Filter by posting date (past_hour, past_24_hours, past_week, past_month) |
| `job_type` | `string | null` | não | `None` | Filter by job type, comma-separated (full_time, part_time, contract, temporary, volunteer, internship, other) |
| `experience_level` | `string | null` | não | `None` | Filter by experience level, comma-separated (internship, entry, associate, mid_senior, director, executive) |
| `work_type` | `string | null` | não | `None` | Filter by work type, comma-separated (on_site, remote, hybrid) |
| `easy_apply` | `boolean` | não | `False` | Only show Easy Apply jobs (default false) |
| `sort_by` | `string | null` | não | `None` | Sort results (date, relevance) |

## `get_saved_jobs`

**Título:** Get Saved Jobs
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** job, scraping

**Descrição:**

> List job postings saved by the authenticated LinkedIn user.

Returns job_ids that can be passed to get_job_details for full info.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `max_pages` | `integer (min=1, max=10)` | não | `3` | Maximum number of saved-jobs pages to load (1-10, default 3) |

## `get_inbox`

**Título:** Get Inbox
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** messaging, scraping

**Descrição:**

> List recent conversations from the LinkedIn messaging inbox.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `limit` | `integer (min=1, max=50)` | não | `20` | Maximum number of conversations to load (1-50, default 20) |

## `get_conversation`

**Título:** Get Conversation
**Read-only:** não
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** messaging, scraping

**Descrição:**

> Read a specific messaging conversation.

Provide either linkedin_username or thread_id to identify the conversation.

When looked up by linkedin_username, resolution searches the messaging
inbox for the participant's display name and click-visits every
matching row to capture its thread ID — LinkedIn's sidebar has no
anchor hrefs or thread-id attributes, so this is the only available
path. Each visit selects the row in the LinkedIn UI and may mark it
as read. Pass thread_id directly to skip this enumeration.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `linkedin_username` | `string | null` | não | `None` | LinkedIn username of the conversation participant |
| `thread_id` | `string | null` | não | `None` | LinkedIn messaging thread ID |
| `index` | `integer (min=0)` | não | `0` | 0-based selector for which thread to open when the participant has multiple threads (e.g. an organic 1-on-1 plus an InMail). Ignored when thread_id is provided. To enumerate thread IDs first, call search_conversations. |

## `search_conversations`

**Título:** Search Conversations
**Read-only:** não
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** messaging, search

**Descrição:**

> Search messages by keyword.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `keywords` | `string` | sim | `—` | Search keywords to filter conversations |
| `limit` | `integer (min=1, max=50)` | não | `20` | Maximum number of search-result rows to enumerate as conversation references (1-50, default 20). Each enumeration selects the row in LinkedIn's UI and may mark it as read, so a low cap is preferable for noisy queries. |

## `send_message`

**Título:** Send Message
**Read-only:** não
**Destrutiva:** sim
**Open world (efeitos externos):** sim
**Tags:** actions, messaging

**Descrição:**

> Send a message to a LinkedIn user.

The recipient must be directly messageable from the profile page. This is a
write operation when confirm_send is True.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `linkedin_username` | `string` | sim | `—` | LinkedIn username of the recipient |
| `message` | `string` | sim | `—` | The message text to send |
| `confirm_send` | `boolean` | sim | `—` | Must be True to send the message |
| `profile_urn` | `string | null` | não | `None` | Optional profile URN (e.g. ACoAAB...) to construct the compose URL directly. Providing this bypasses the Message-button lookup and is more reliable when available. Obtain via get_person_profile. Note: inbox may not always show all messages; use search_conversations as a fallback. |

## `get_feed`

**Título:** Get Feed
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** feed, scraping

**Descrição:**

> Get posts from the authenticated user's LinkedIn feed.

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `num_posts` | `integer (min=1, max=50)` | não | `10` | Number of posts to fetch (1-50, default 10).        Posts are loaded in batches of ~5 as the page scrolls,        so the actual count may slightly exceed the target. |

## `search_posts`

**Título:** Search Posts
**Read-only:** sim
**Destrutiva:** não
**Open world (efeitos externos):** sim
**Tags:** post, search

**Descrição:**

> Search LinkedIn posts/content globally by keyword (the "Posts" tab).

Use this to catch informal hiring posts ("we're hiring", "Buscamos
...", "estamos contratando", "join our team") that often appear before
a formal job listing exists. This is global content search, distinct
from get_feed (your own home feed) and get_company_posts (one
company's page).

**Parâmetros de entrada:**

| Campo | Tipo | Obrigatório | Default | Descrição |
|---|---|---|---|---|
| `keywords` | `string` | sim | `—` | Search keywords (e.g., "Buscamos Unity", "AI automation hiring") |
| `date_posted` | `string | null` | não | `None` | Optional recency filter. One of "past-24h", "past-week", "past-month"; the "past_24_hours" / "past_week" / "past_month" spellings used by search_jobs are accepted too. Omit for any time. |
| `max_pages` | `integer (min=1, max=10)` | não | `3` | Scroll depth as result "pages" of ~5 scrolls each (1-10, default 3). Content search is an infinite scroll, so this caps how far the page is scrolled rather than fetching discrete pages. |

## `close_session`

**Título:** Close Session
**Read-only:** não
**Destrutiva:** sim
**Open world (efeitos externos):** não
**Tags:** session

**Descrição:**

> Close the current browser session and clean up resources.

**Parâmetros de entrada:** nenhum.
