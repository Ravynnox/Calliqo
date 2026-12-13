import { QueryClientProvider } from '@tanstack/react-query'
import type { QueryClient } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../../App'
import { createQueryClient } from '../../lib/query-client'

const session = {
  authenticated: true,
  emailVerified: true,
  userId: '33333333-3333-4333-8333-333333333333',
}

const team = {
  id: '11111111-1111-4111-8111-111111111111',
  organizationId: '22222222-2222-4222-8222-222222222222',
  organizationName: 'Northside Football',
  name: 'Northside Wolves',
  role: 'Owner',
}

const created = {
  organizationId: team.organizationId,
  team,
}

const fetchMock = vi.fn<typeof fetch>()
const clients: QueryClient[] = []

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: {
      'Content-Type': 'application/json',
    },
  })
}

function defaultResponse(input: RequestInfo | URL): Response {
  const path = String(input)

  if (path === '/api/v1/auth/session') {
    return json(session)
  }

  if (path === '/api/v1/auth/csrf') {
    return json({ requestToken: 'test-csrf-token' })
  }

  if (path === '/api/v1/organizations') {
    return json(created, 201)
  }

  if (path === '/api/v1/teams') {
    return json([team])
  }

  if (path === `/api/v1/teams/${team.id}`) {
    return json(team)
  }

  return json({}, 404)
}

function renderForm() {
  const client = createQueryClient()
  clients.push(client)

  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/organizations/new']}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

async function fillForm(user: ReturnType<typeof userEvent.setup>) {
  await user.type(
    await screen.findByRole('textbox', {
      name: 'Organization name',
    }),
    '  Northside Football  ',
  )

  await user.type(
    screen.getByRole('textbox', {
      name: 'First team name',
    }),
    '  Northside Wolves  ',
  )
}

function callsTo(path: string) {
  return fetchMock.mock.calls.filter(
    ([input]) => String(input) === path,
  )
}

beforeEach(() => {
  fetchMock.mockReset()
  fetchMock.mockImplementation(async (input) => defaultResponse(input))
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => {
  for (const client of clients) {
    client.clear()
  }

  clients.length = 0
  vi.unstubAllGlobals()
})

describe('Organization creation', () => {
  it('rejects whitespace-only names before making a request', async () => {
    const user = userEvent.setup()
    renderForm()

    await user.type(
      await screen.findByRole('textbox', {
        name: 'Organization name',
      }),
      '   ',
    )

    await user.type(
      screen.getByRole('textbox', {
        name: 'First team name',
      }),
      '   ',
    )

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    expect(
      await screen.findByText('Enter an organization name.'),
    ).toBeInTheDocument()

    expect(screen.getByText('Enter a team name.')).toBeInTheDocument()
    expect(callsTo('/api/v1/auth/csrf')).toHaveLength(0)
    expect(callsTo('/api/v1/organizations')).toHaveLength(0)
  })

  it('submits trimmed names with CSRF and opens the saved team', async () => {
    const user = userEvent.setup()
    renderForm()
    await fillForm(user)

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: team.name,
      }),
    ).toBeInTheDocument()

    expect(callsTo('/api/v1/auth/csrf')).toHaveLength(1)

    const requests = callsTo('/api/v1/organizations')
    expect(requests).toHaveLength(1)

    const options = requests[0][1]

    expect(options).toEqual(
      expect.objectContaining({
        method: 'POST',
        credentials: 'same-origin',
        headers: expect.objectContaining({
          'Content-Type': 'application/json',
          'X-CSRF-TOKEN': 'test-csrf-token',
        }),
      }),
    )

    expect(JSON.parse(String(options?.body))).toEqual({
      organizationName: 'Northside Football',
      teamName: 'Northside Wolves',
    })

    expect(callsTo(`/api/v1/teams/${team.id}`)).toHaveLength(1)
  })

  it('shows server field errors and preserves entered values', async () => {
    const user = userEvent.setup()

    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/organizations'
        ? json(
            {
              title: 'One or more validation errors occurred.',
              errors: {
                teamName: ['Choose a different team name.'],
              },
              traceId: 'test-trace',
            },
            400,
          )
        : defaultResponse(input),
    )

    renderForm()
    await fillForm(user)

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    expect(
      await screen.findByText('Choose a different team name.'),
    ).toBeInTheDocument()

    expect(
      screen.getByRole('textbox', { name: 'First team name' }),
    ).toHaveValue('  Northside Wolves  ')

    expect(
      screen.getByRole('textbox', { name: 'First team name' }),
    ).toHaveAttribute('aria-invalid', 'true')
  })

  it('blocks the form for an unverified email even through its URL', async () => {
    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/auth/session'
        ? json({ ...session, emailVerified: false })
        : defaultResponse(input),
    )

    renderForm()

    expect(
      await screen.findByRole('heading', {
        name: 'Verify your email to continue',
      }),
    ).toBeInTheDocument()

    expect(
      screen.queryByRole('button', {
        name: 'Create organization and team',
      }),
    ).not.toBeInTheDocument()

    expect(callsTo('/api/v1/auth/csrf')).toHaveLength(0)
    expect(callsTo('/api/v1/organizations')).toHaveLength(0)
  })

  it('returns to sign-in if fetching CSRF returns 401', async () => {
    const user = userEvent.setup()

    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/auth/csrf'
        ? json({}, 401)
        : defaultResponse(input),
    )

    renderForm()
    await fillForm(user)

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    expect(
      await screen.findByRole('link', {
        name: 'Sign in or create an account',
      }),
    ).toBeInTheDocument()

    expect(callsTo('/api/v1/organizations')).toHaveLength(0)
  })

  it('fetches CSRF again when the coach deliberately retries a rejected request', async () => {
    const user = userEvent.setup()
    let attempts = 0

    fetchMock.mockImplementation(async (input) => {
      if (String(input) === '/api/v1/organizations') {
        attempts += 1

        if (attempts === 1) {
          return json(
            {
              title: 'Invalid request.',
              detail: 'Refresh the page and try again.',
            },
            400,
          )
        }
      }

      return defaultResponse(input)
    })

    renderForm()
    await fillForm(user)

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    expect(
      await screen.findByText('Refresh the page and try again.'),
    ).toBeInTheDocument()

    expect(callsTo('/api/v1/organizations')).toHaveLength(1)

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: team.name,
      }),
    ).toBeInTheDocument()

    expect(callsTo('/api/v1/auth/csrf')).toHaveLength(2)
    expect(callsTo('/api/v1/organizations')).toHaveLength(2)
  })

  it('blocks duplicate pending submissions and explains an uncertain network result', async () => {
    const user = userEvent.setup()
    let rejectPost!: (reason?: unknown) => void

    const pendingPost = new Promise<Response>((_resolve, reject) => {
      rejectPost = reject
    })

    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/organizations'
        ? pendingPost
        : defaultResponse(input),
    )

    renderForm()
    await fillForm(user)

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    await waitFor(() => {
      expect(
        screen.getByRole('button', { name: 'Creating...' }),
      ).toBeDisabled()
    })

    await user.click(
      screen.getByRole('button', { name: 'Creating...' }),
    )

    expect(callsTo('/api/v1/organizations')).toHaveLength(1)

    rejectPost(new TypeError('Failed to fetch'))

    expect(await screen.findByRole('alert')).toHaveTextContent(
      "We couldn't confirm whether your organization was created.",
    )

    expect(
      screen.getByRole('textbox', { name: 'Organization name' }),
    ).toHaveValue('  Northside Football  ')

    expect(callsTo('/api/v1/organizations')).toHaveLength(1)
  })

  it('returns to sign-in if creation itself returns 401', async () => {
    const user = userEvent.setup()

    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/organizations'
        ? json({}, 401)
        : defaultResponse(input),
    )

    renderForm()
    await fillForm(user)

    await user.click(
      screen.getByRole('button', {
        name: 'Create organization and team',
      }),
    )

    expect(
      await screen.findByRole('link', {
        name: 'Sign in or create an account',
      }),
    ).toBeInTheDocument()

    expect(callsTo('/api/v1/organizations')).toHaveLength(1)
  })
})