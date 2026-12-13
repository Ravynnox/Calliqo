import { QueryClientProvider } from '@tanstack/react-query'
import type { QueryClient } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { createQueryClient } from './lib/query-client'

const team = {
  id: '11111111-1111-4111-8111-111111111111',
  organizationId: '22222222-2222-4222-8222-222222222222',
  organizationName: 'Northside Football',
  name: 'Northside Wolves',
  role: 'Owner',
}

const session = {
  authenticated: true,
  emailVerified: true,
  userId: '33333333-3333-4333-8333-333333333333',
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

  if (path === '/api/v1/teams') {
    return json([])
  }

  if (path === `/api/v1/teams/${team.id}`) {
    return json(team)
  }

  return json({}, 404)
}

function renderApp(path = '/') {
  const client = createQueryClient()
  clients.push(client)

  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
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

describe('Calliqo workspace', () => {
  it('offers backend sign-in when the session returns 401', async () => {
    fetchMock.mockResolvedValue(json({}, 401))

    renderApp()

    expect(
      await screen.findByRole('link', {
        name: 'Sign in or create an account',
      }),
    ).toHaveAttribute('href', '/auth/login')

    expect(fetchMock).not.toHaveBeenCalledWith(
      '/api/v1/teams',
      expect.anything(),
    )
  })

  it('shows a connection error and supports retry', async () => {
    const user = userEvent.setup()
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))

    renderApp()

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Unable to load your workspace',
    )

    expect(
      screen.queryByRole('heading', { name: 'No teams yet' }),
    ).not.toBeInTheDocument()

    fetchMock.mockImplementation(async (input) => defaultResponse(input))

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(
      await screen.findByRole('heading', { name: 'No teams yet' }),
    ).toBeInTheDocument()
  })

  it('shows the empty state for an authenticated coach without teams', async () => {
    renderApp()

    expect(
      await screen.findByRole('heading', { name: 'No teams yet' }),
    ).toBeInTheDocument()

    expect(
      screen.getByRole('link', { name: 'Sign out' }),
    ).toHaveAttribute('href', '/auth/logout')
  })

  it('lists the teams returned by the API', async () => {
    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/teams'
        ? json([team])
        : defaultResponse(input),
    )

    renderApp()

    const link = await screen.findByRole('link', {
      name: /Northside Wolves/,
    })

    expect(link).toHaveAttribute('href', `/teams/${team.id}`)
    expect(link).toHaveTextContent(team.organizationName)
    expect(link).toHaveTextContent('Owner')
  })

  it('opens the selected team using its detail endpoint', async () => {
    const user = userEvent.setup()

    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/teams'
        ? json([team])
        : defaultResponse(input),
    )

    renderApp()

    await user.click(
      await screen.findByRole('link', { name: /Northside Wolves/ }),
    )

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: team.name,
      }),
    ).toBeInTheDocument()

    expect(
      screen.getByRole('heading', { name: 'Team overview' }),
    ).toBeInTheDocument()

    expect(fetchMock).toHaveBeenCalledWith(
      `/api/v1/teams/${team.id}`,
      expect.objectContaining({
        credentials: 'same-origin',
        cache: 'no-store',
      }),
    )
  })

  it('shows an unavailable team when the API returns 404', async () => {
    fetchMock.mockImplementation(async (input) =>
      String(input) === `/api/v1/teams/${team.id}`
        ? json({}, 404)
        : defaultResponse(input),
    )

    renderApp(`/teams/${team.id}`)

    expect(
      await screen.findByRole('heading', { name: 'Team unavailable' }),
    ).toBeInTheDocument()
  })

  it('returns to sign-in when a protected team request returns 401', async () => {
    fetchMock.mockImplementation(async (input) =>
      String(input) === '/api/v1/teams'
        ? json({}, 401)
        : defaultResponse(input),
    )

    renderApp()

    expect(
      await screen.findByRole('link', {
        name: 'Sign in or create an account',
      }),
    ).toBeInTheDocument()

    expect(
      screen.queryByRole('heading', { name: 'Your teams' }),
    ).not.toBeInTheDocument()
  })

  it('rejects an invalid team URL without requesting team details', async () => {
    renderApp('/teams/not-a-guid')

    expect(
      await screen.findByRole('heading', { name: 'Team unavailable' }),
    ).toBeInTheDocument()

    expect(fetchMock).not.toHaveBeenCalledWith(
      '/api/v1/teams/not-a-guid',
      expect.anything(),
    )
  })
})