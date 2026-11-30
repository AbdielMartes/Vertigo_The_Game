using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.PrivateInvitations.Smoke;

internal sealed record RegisteredClient(ServiceProvider Provider, UserSession Session);
