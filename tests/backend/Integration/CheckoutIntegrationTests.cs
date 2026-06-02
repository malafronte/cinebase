using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class CheckoutIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CheckoutIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CH1_GetSeatMap_ReturnsSeatMapWithAvailableSeats()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var response = await client.GetAsync("/checkout/shows/1/seat-map");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.ShowId);
        Assert.Equal("Film Test", payload.FilmTitolo);
        Assert.Equal("Cinema Test", payload.CinemaNome);
        Assert.Equal("Sala 1", payload.SalaNome);
        Assert.Equal(10m, payload.PrezzoMinimo);
        Assert.Equal(10m, payload.PrezzoMassimo);
        Assert.Equal(5, payload.Posti.Count);
        Assert.All(payload.Posti, p => Assert.Equal(SeatStatus.Available, p.Stato));
        Assert.All(payload.Posti, p => Assert.Equal(10m, p.PrezzoTotale));
    }

    [Fact]
    public async Task CH2_GetSeatMap_ShowNotFound_ReturnsNotFound()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateUserClient(1);

        var response = await client.GetAsync("/checkout/shows/999/seat-map");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CH3_CreateHold_ReturnsHoldToken()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var request = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 2 }
        };

        var response = await client.PostAsJsonAsync("/checkout/holds", request);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(payload);
        Assert.NotEmpty(payload.HoldToken);
        Assert.Equal(2, payload.SalaPostoIds.Count);
        Assert.Empty(payload.Conflitti);
    }

    [Fact]
    public async Task CH4_CreateHold_ExceedsMaxSeats_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db, seatCount: 15));
        var client = _factory.CreateUserClient(1);

        var request = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = Enumerable.Range(1, 11).ToList()
        };

        var response = await client.PostAsJsonAsync("/checkout/holds", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CH5_CreateHold_ConflictOnAlreadyHeldByOther_ReturnsConflict()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client1 = _factory.CreateUserClient(1);
        var client2 = _factory.CreateUserClient(2);

        var hold1 = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var response1 = await client1.PostAsJsonAsync("/checkout/holds", hold1);
        response1.EnsureSuccessStatusCode();

        var hold2 = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var response2 = await client2.PostAsJsonAsync("/checkout/holds", hold2);

        Assert.Equal(HttpStatusCode.Conflict, response2.StatusCode);
        var payload = await response2.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(payload);
        Assert.NotEmpty(payload.Conflitti);
    }

    [Fact]
    public async Task CH6_CreateHold_SameUserCanExtendHold()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var hold1 = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var response1 = await client.PostAsJsonAsync("/checkout/holds", hold1);
        response1.EnsureSuccessStatusCode();

        var hold2 = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 2 }
        };

        var response2 = await client.PostAsJsonAsync("/checkout/holds", hold2);
        response2.EnsureSuccessStatusCode();

        var payload = await response2.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(payload);
        Assert.Equal(2, payload.SalaPostoIds.Count);
    }

    [Fact]
    public async Task CH7_RefreshHold_ExtendsExpiration()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var response = await client.PostAsync($"/checkout/holds/{holdPayload.HoldToken}/refresh", null);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(payload);
        Assert.Equal(holdPayload.HoldToken, payload.HoldToken);
        Assert.True(payload.ScadeAtUtc > holdPayload.ScadeAtUtc);
    }

    [Fact]
    public async Task CH8_ReleaseHold_RemovesHold()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var response = await client.DeleteAsync($"/checkout/holds/{holdPayload.HoldToken}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var seatMapResponse = await client.GetAsync("/checkout/shows/1/seat-map");
        seatMapResponse.EnsureSuccessStatusCode();
        var seatMap = await seatMapResponse.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(seatMap);
        var posto1 = seatMap.Posti.First(p => p.SalaPostoId == 1);
        Assert.Equal(SeatStatus.Available, posto1.Stato);
    }

    [Fact]
    public async Task CH9_CreateOrdine_FromValidHold_CreatesPendingOrder()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 2 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineRequest = new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken
        };

        var response = await client.PostAsJsonAsync("/checkout/orders", ordineRequest);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(payload);
        Assert.Equal(2, payload.NumeroBiglietti);
        Assert.Equal("Pending", payload.Stato);
        Assert.Equal(20m, payload.TotaleLordo);
    }

    [Fact]
    public async Task CH10_CreateOrderIdempotent_SameHoldToken_ReturnsExistingOrder()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineRequest = new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken
        };

        var response1 = await client.PostAsJsonAsync("/checkout/orders", ordineRequest);
        response1.EnsureSuccessStatusCode();
        var payload1 = await response1.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(payload1);

        var response2 = await client.PostAsJsonAsync("/checkout/orders", ordineRequest);
        response2.EnsureSuccessStatusCode();
        var payload2 = await response2.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(payload2);

        Assert.Equal(payload1.Id, payload2.Id);
    }

    [Fact]
    public async Task CH11_GetOrdiniByUser_ReturnsUserOrders()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineRequest = new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken
        };

        await client.PostAsJsonAsync("/checkout/orders", ordineRequest);

        var response = await client.GetAsync("/checkout/orders");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<List<OrdineSummaryDTO>>();
        Assert.NotNull(payload);
        Assert.Single(payload);
    }

    [Fact]
    public async Task CH12_GetOrdineById_WithOwnershipCheck_ReturnsOrder()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineRequest = new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken
        };

        var ordineResponse = await client.PostAsJsonAsync("/checkout/orders", ordineRequest);
        ordineResponse.EnsureSuccessStatusCode();
        var ordinePayload = await ordineResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(ordinePayload);

        var response = await client.GetAsync($"/checkout/orders/{ordinePayload.Id}");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(payload);
        Assert.Equal(ordinePayload.Id, payload.Id);
    }

    [Fact]
    public async Task CH13_GetOrdineById_OtherUser_ReturnsNotFound()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client1 = _factory.CreateUserClient(1);
        var client2 = _factory.CreateUserClient(2);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var holdResponse = await client1.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineRequest = new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken
        };

        var ordineResponse = await client1.PostAsJsonAsync("/checkout/orders", ordineRequest);
        ordineResponse.EnsureSuccessStatusCode();
        var ordinePayload = await ordineResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(ordinePayload);

        var response = await client2.GetAsync($"/checkout/orders/{ordinePayload.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CH14_SeatMap_ShowsHeldByMe_AfterHold()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        await client.PostAsJsonAsync("/checkout/holds", holdRequest);

        var response = await client.GetAsync("/checkout/shows/1/seat-map");
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(payload);
        var posto1 = payload.Posti.First(p => p.SalaPostoId == 1);
        Assert.Equal(SeatStatus.HeldByMe, posto1.Stato);
        Assert.False(string.IsNullOrWhiteSpace(payload.HoldToken));
        Assert.NotNull(payload.ScadeAtUtc);
    }

    [Fact]
    public async Task CH15_SeatMap_ShowsHeldByOther_AfterOtherUserHold()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client1 = _factory.CreateUserClient(1);
        var client2 = _factory.CreateUserClient(2);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        await client1.PostAsJsonAsync("/checkout/holds", holdRequest);

        var response = await client2.GetAsync("/checkout/shows/1/seat-map");
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(payload);
        var posto1 = payload.Posti.First(p => p.SalaPostoId == 1);
        Assert.Equal(SeatStatus.HeldByOther, posto1.Stato);
    }

    [Fact]
    public async Task CH16_ConcurrentHoldOnSameSeat_OnlyOneSucceeds()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client1 = _factory.CreateUserClient(1);
        var client2 = _factory.CreateUserClient(2);

        var request = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var task1 = client1.PostAsJsonAsync("/checkout/holds", request);
        var task2 = client2.PostAsJsonAsync("/checkout/holds", request);

        var results = await Task.WhenAll(task1, task2);

        var successCount = 0;
        if (results[0].IsSuccessStatusCode) successCount++;
        if (results[1].IsSuccessStatusCode) successCount++;

        Assert.Equal(1, successCount);
    }

    [Fact]
    public async Task CH17_ConcurrentHoldOnMultipleSeats_PartialConflictHandled()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client1 = _factory.CreateUserClient(1);
        var client2 = _factory.CreateUserClient(2);

        var request1 = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 2 }
        };

        var request2 = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 2, 3 }
        };

        var task1 = client1.PostAsJsonAsync("/checkout/holds", request1);
        var task2 = client2.PostAsJsonAsync("/checkout/holds", request2);

        var results = await Task.WhenAll(task1, task2);

        var response1 = results[0];
        var response2 = results[1];

        var success1 = response1.IsSuccessStatusCode;
        var success2 = response2.IsSuccessStatusCode;

        if (success1 && success2)
        {
            var payload1 = await response1.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
            var payload2 = await response2.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
            Assert.NotNull(payload1);
            Assert.NotNull(payload2);
            var commonSeats = payload1.SalaPostoIds.Intersect(payload2.SalaPostoIds).ToList();
            Assert.Empty(commonSeats);
        }
        else
        {
            Assert.True(!success1 || !success2);
        }
    }

    [Fact]
    public async Task CH18_CreateOrdineWithIdempotencyKey_PreventsDuplicate()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var idempotencyKey = $"idem-{Guid.NewGuid():N}";
        var ordineRequest = new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken,
            IdempotencyKey = idempotencyKey
        };

        var response1 = await client.PostAsJsonAsync("/checkout/orders", ordineRequest);
        response1.EnsureSuccessStatusCode();
        var payload1 = await response1.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(payload1);

        var response2 = await client.PostAsJsonAsync("/checkout/orders", ordineRequest);
        response2.EnsureSuccessStatusCode();
        var payload2 = await response2.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(payload2);

        Assert.Equal(payload1.Id, payload2.Id);
    }

    [Fact]
    public async Task CH19_CreateOrdine_EmptyHoldToken_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var request = new CreateOrdineRequestDTO
        {
            HoldToken = ""
        };

        var response = await client.PostAsJsonAsync("/checkout/orders", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CH20_CreateOrdine_InvalidHoldToken_ReturnsConflict()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var request = new CreateOrdineRequestDTO
        {
            HoldToken = "invalid-token-nonexistent"
        };

        var response = await client.PostAsJsonAsync("/checkout/orders", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CH21_GetSeatMap_PriceRange_UsesOnlySeatCategoriesPresentInSala()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaSalaFilmShowWithPostiAsync(db, seatCount: 2);
            db.Set<ShowSeatPrice>().AddRange(
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Platea, PrezzoBase = 10m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Galleria, PrezzoBase = 10m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Vip, PrezzoBase = 12m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Access, PrezzoBase = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(1);

        var response = await client.GetAsync("/checkout/shows/1/seat-map");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(payload);
        Assert.Equal(10m, payload.PrezzoMinimo);
        Assert.Equal(10m, payload.PrezzoMassimo);
        Assert.All(payload.Posti, posto => Assert.Equal(SeatCategory.Platea.ToString(), posto.SeatCategory));
    }

    [Fact]
    public async Task CH22_GetSeatMap_PriceRange_IncludesZeroPricedSeatsPresentInSala()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaSalaFilmShowWithPostiAsync(db, seatCount: 2);

            var seats = await db.SalaPosti.OrderBy(p => p.Id).ToListAsync();
            seats[0].SeatCategory = SeatCategory.Access;
            seats[0].Settore = "ACCESS";
            seats[0].IsWheelchair = true;
            seats[1].SeatCategory = SeatCategory.Vip;
            seats[1].Settore = "VIP";

            db.Set<ShowSeatPrice>().AddRange(
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Platea, PrezzoBase = 10m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Galleria, PrezzoBase = 10m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Vip, PrezzoBase = 12m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Access, PrezzoBase = 0m });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(1);

        var response = await client.GetAsync("/checkout/shows/1/seat-map");

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(payload);
        Assert.Equal(0m, payload.PrezzoMinimo);
        Assert.Equal(12m, payload.PrezzoMassimo);
        Assert.Equal(new[] { 0m, 12m }, payload.Posti.Select(posto => posto.PrezzoTotale).OrderBy(prezzo => prezzo).ToArray());
    }

    [Fact]
    public async Task CH23_CreateOrdine_MixedPlateaAndVip_CalculatesCorrectTotalFromPerSeatPrices()
    {
        await _factory.ResetDatabaseAsync(db => SeedMixedCategoryShowAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 3 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineResponse = await client.PostAsJsonAsync("/checkout/orders", new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken,
            IdempotencyKey = $"mixed-{Guid.NewGuid():N}"
        });

        ordineResponse.EnsureSuccessStatusCode();
        var ordinePayload = await ordineResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(ordinePayload);
        Assert.Equal(2, ordinePayload.NumeroBiglietti);
        Assert.Equal("Pending", ordinePayload.Stato);
        Assert.Equal(22m, ordinePayload.TotaleLordo);
    }

    [Fact]
    public async Task CH24_CreateOrdine_WithAccessCategoria_AppliesDiscountedPricing()
    {
        await _factory.ResetDatabaseAsync(db => SeedMixedCategoryShowAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 2 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineResponse = await client.PostAsJsonAsync("/checkout/orders", new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken,
            IdempotencyKey = $"access-{Guid.NewGuid():N}"
        });

        ordineResponse.EnsureSuccessStatusCode();
        var ordinePayload = await ordineResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(ordinePayload);
        Assert.Equal(1, ordinePayload.NumeroBiglietti);
        Assert.Equal(8m, ordinePayload.TotaleLordo);
    }

    [Fact]
    public async Task CH25_SnapshotImmutability_ChangingListinoAfterHold_DoesNotAffectHoldPrices()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaSalaFilmShowWithPostiAsync(db, seatCount: 5);
            db.Set<ShowSeatPrice>().AddRange(
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Platea, PrezzoBase = 10m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Galleria, PrezzoBase = 10m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Vip, PrezzoBase = 12m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Access, PrezzoBase = 8m });
            await db.SaveChangesAsync();
        });
        var client = _factory.CreateUserClient(1);

        var holdRequest = new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 2 }
        };

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FilmAPI.Data.FilmDbContext>();
            var show = await db.Shows.Include(s => s.SeatPrices).FirstAsync(s => s.Id == 1);
            show.PrezzoBase = 50m;
            db.Set<ShowSeatPrice>().RemoveRange(show.SeatPrices);
            db.Set<ShowSeatPrice>().AddRange(
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Platea, PrezzoBase = 50m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Galleria, PrezzoBase = 50m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Vip, PrezzoBase = 60m },
                new ShowSeatPrice { ShowId = 1, SeatCategory = SeatCategory.Access, PrezzoBase = 40m });
            await db.SaveChangesAsync();
        }

        var ordineResponse = await client.PostAsJsonAsync("/checkout/orders", new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken,
            IdempotencyKey = $"snapshot-{Guid.NewGuid():N}"
        });

        ordineResponse.EnsureSuccessStatusCode();
        var ordinePayload = await ordineResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(ordinePayload);
        Assert.Equal(20m, ordinePayload.TotaleLordo);
    }

    [Fact]
    public async Task CH26_CreateHold_SameUserChangingSelection_ReleasesSeatsRemovedFromSelection()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var firstHold = await client.PostAsJsonAsync("/checkout/holds", new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 2 }
        });
        firstHold.EnsureSuccessStatusCode();

        var updatedHold = await client.PostAsJsonAsync("/checkout/holds", new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 2 }
        });
        updatedHold.EnsureSuccessStatusCode();

        var seatMapResponse = await client.GetAsync("/checkout/shows/1/seat-map");
        seatMapResponse.EnsureSuccessStatusCode();
        var seatMap = await seatMapResponse.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(seatMap);
        Assert.Equal(SeatStatus.Available, seatMap.Posti.First(p => p.SalaPostoId == 1).Stato);
        Assert.Equal(SeatStatus.HeldByMe, seatMap.Posti.First(p => p.SalaPostoId == 2).Stato);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        var holdStates = await db.ShowPostiStato
            .Where(sps => sps.ShowId == 1 && sps.UserId == 1 && sps.Stato == ShowPostoState.Hold)
            .OrderBy(sps => sps.SalaPostoId)
            .ToListAsync();

        Assert.Single(holdStates);
        Assert.Equal(2, holdStates[0].SalaPostoId);
    }

    [Fact]
    public async Task CH27_GetSeatMap_WithPendingOrder_ReturnsActiveOrderContextForResume()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1, 2 }
        });
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        var ordineResponse = await client.PostAsJsonAsync("/checkout/orders", new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken,
            IdempotencyKey = $"resume-{Guid.NewGuid():N}"
        });
        ordineResponse.EnsureSuccessStatusCode();
        var ordinePayload = await ordineResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(ordinePayload);

        var seatMapResponse = await client.GetAsync("/checkout/shows/1/seat-map");
        seatMapResponse.EnsureSuccessStatusCode();
        var seatMap = await seatMapResponse.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(seatMap);
        Assert.Equal(ordinePayload.Id, seatMap.OrdineAttivoId);
        Assert.Equal("Pending", seatMap.OrdineAttivoStato);
        Assert.Equal(holdPayload.HoldToken, seatMap.HoldToken);
        Assert.Equal(new[] { 1, 2 }, seatMap.Posti.Where(p => p.Stato == SeatStatus.HeldByMe).Select(p => p.SalaPostoId).OrderBy(id => id).ToArray());
    }

    [Fact]
    public async Task CH28_GetSeatMap_NormalizesLegacyMultipleHoldTokens_ForCurrentUser()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            await SeedCinemaSalaFilmShowWithPostiAsync(db);
            db.ShowPostiStato.AddRange(
                new ShowPostoStato
                {
                    ShowId = 1,
                    SalaPostoId = 1,
                    UserId = 1,
                    Stato = ShowPostoState.Hold,
                    HoldToken = "legacy-hold-a",
                    ScadeAtUtc = DateTime.UtcNow.AddMinutes(8),
                    UpdatedAtUtc = DateTime.UtcNow.AddMinutes(-2)
                },
                new ShowPostoStato
                {
                    ShowId = 1,
                    SalaPostoId = 2,
                    UserId = 1,
                    Stato = ShowPostoState.Hold,
                    HoldToken = "legacy-hold-b",
                    ScadeAtUtc = DateTime.UtcNow.AddMinutes(9),
                    UpdatedAtUtc = DateTime.UtcNow.AddMinutes(-1)
                });
            await db.SaveChangesAsync();
        });

        var client = _factory.CreateUserClient(1);

        var seatMapResponse = await client.GetAsync("/checkout/shows/1/seat-map");
        seatMapResponse.EnsureSuccessStatusCode();
        var seatMap = await seatMapResponse.Content.ReadFromJsonAsync<SeatMapDTO>();
        Assert.NotNull(seatMap);
        Assert.False(string.IsNullOrWhiteSpace(seatMap.HoldToken));
        Assert.Equal(new[] { 1, 2 }, seatMap.Posti.Where(p => p.Stato == SeatStatus.HeldByMe).Select(p => p.SalaPostoId).OrderBy(id => id).ToArray());

        var ordineResponse = await client.PostAsJsonAsync("/checkout/orders", new CreateOrdineRequestDTO
        {
            HoldToken = seatMap.HoldToken!,
            IdempotencyKey = $"legacy-merge-{Guid.NewGuid():N}"
        });
        ordineResponse.EnsureSuccessStatusCode();
        var ordinePayload = await ordineResponse.Content.ReadFromJsonAsync<OrdineSummaryDTO>();
        Assert.NotNull(ordinePayload);
        Assert.Equal(2, ordinePayload.NumeroBiglietti);
    }

    [Fact]
    public async Task CH29_GetSeatMap_WithHold_SerializesScadeAtUtcAsUtcTimestamp()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        });
        holdResponse.EnsureSuccessStatusCode();

        var seatMapResponse = await client.GetAsync("/checkout/shows/1/seat-map");
        seatMapResponse.EnsureSuccessStatusCode();

        var json = await seatMapResponse.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var expiresAt = document.RootElement.GetProperty("scadeAtUtc").GetString();

        Assert.False(string.IsNullOrWhiteSpace(expiresAt));
        Assert.True(expiresAt!.EndsWith("Z", StringComparison.Ordinal), $"Expected UTC timestamp ending with 'Z', got '{expiresAt}'.");
    }

    [Fact]
    public async Task CH30_GetSeatMap_UnpublishedShow_ReturnsNotFound()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db, isPublished: false));
        var client = _factory.CreateUserClient(1);

        var response = await client.GetAsync("/checkout/shows/1/seat-map");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CH31_CreateHold_UnpublishedShow_ReturnsNotFound()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db, isPublished: false));
        var client = _factory.CreateUserClient(1);

        var response = await client.PostAsJsonAsync("/checkout/holds", new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CH32_CreateOrdine_WhenShowBecomesUnpublished_ReturnsConflict()
    {
        await _factory.ResetDatabaseAsync(db => SeedCinemaSalaFilmShowWithPostiAsync(db));
        var client = _factory.CreateUserClient(1);

        var holdResponse = await client.PostAsJsonAsync("/checkout/holds", new SeatHoldRequestDTO
        {
            ShowId = 1,
            SalaPostoIds = new List<int> { 1 }
        });
        holdResponse.EnsureSuccessStatusCode();
        var holdPayload = await holdResponse.Content.ReadFromJsonAsync<SeatHoldResponseDTO>();
        Assert.NotNull(holdPayload);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
            var show = await db.Shows.SingleAsync(s => s.Id == 1);
            show.IsPublished = false;
            show.PublishAtUtc = DateTime.UtcNow.AddDays(1);
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync("/checkout/orders", new CreateOrdineRequestDTO
        {
            HoldToken = holdPayload.HoldToken
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    private static async Task SeedMixedCategoryShowAsync(FilmAPI.Data.FilmDbContext db)
    {
        var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
        db.Cinemas.Add(cinema);
        await db.SaveChangesAsync();

        var sala = new Sala
        {
            CinemaId = cinema.Id,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 1",
            Supplemento = 0,
            IsAttiva = true
        };
        db.Sale.Add(sala);
        await db.SaveChangesAsync();

        db.SalaPosti.Add(new SalaPosto { SalaId = sala.Id, Settore = "PLATEA", Fila = 1, Numero = 1, SeatCategory = SeatCategory.Platea, IsAttivo = true });
        db.SalaPosti.Add(new SalaPosto { SalaId = sala.Id, Settore = "ACCESS", Fila = 1, Numero = 2, SeatCategory = SeatCategory.Access, IsWheelchair = true, IsAttivo = true });
        db.SalaPosti.Add(new SalaPosto { SalaId = sala.Id, Settore = "VIP", Fila = 1, Numero = 3, SeatCategory = SeatCategory.Vip, IsAttivo = true });
        db.SalaPosti.Add(new SalaPosto { SalaId = sala.Id, Settore = "GALLERIA", Fila = 2, Numero = 1, SeatCategory = SeatCategory.Galleria, IsAttivo = true });
        await db.SaveChangesAsync();

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        var film = new Film
        {
            Titolo = "Film Test",
            Durata = 120,
            RegistaId = regista.Id,
            DataProduzione = new DateTime(2024, 1, 1)
        };
        db.Films.Add(film);
        await db.SaveChangesAsync();

        var user1 = new User
        {
            Email = "user1@checkout.com",
            NormalizedEmail = "USER1@CHECKOUT.COM",
            PasswordHash = "hash",
            Nome = "User",
            Cognome = "One",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow,
            CreditoResiduo = 0
        };
        db.Users.Add(user1);

        var user2 = new User
        {
            Email = "user2@checkout.com",
            NormalizedEmail = "USER2@CHECKOUT.COM",
            PasswordHash = "hash",
            Nome = "User",
            Cognome = "Two",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow,
            CreditoResiduo = 0
        };
        db.Users.Add(user2);
        await db.SaveChangesAsync();

        var show = new Show
        {
            CinemaId = cinema.Id,
            SalaId = sala.Id,
            FilmId = film.Id,
            StartAtUtc = DateTime.UtcNow.AddHours(1),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0
        };
        db.Shows.Add(show);
        await db.SaveChangesAsync();

        db.Set<ShowSeatPrice>().AddRange(
            new ShowSeatPrice { ShowId = show.Id, SeatCategory = SeatCategory.Platea, PrezzoBase = 10m },
            new ShowSeatPrice { ShowId = show.Id, SeatCategory = SeatCategory.Galleria, PrezzoBase = 10m },
            new ShowSeatPrice { ShowId = show.Id, SeatCategory = SeatCategory.Vip, PrezzoBase = 12m },
            new ShowSeatPrice { ShowId = show.Id, SeatCategory = SeatCategory.Access, PrezzoBase = 8m });
        await db.SaveChangesAsync();
    }

    private static async Task SeedCinemaSalaFilmShowWithPostiAsync(FilmAPI.Data.FilmDbContext db, int seatCount = 5, bool isPublished = true)
    {
        var cinema = new Cinema { Nome = "Cinema Test", Citta = "Roma", Indirizzo = "Via Test 1" };
        db.Cinemas.Add(cinema);
        await db.SaveChangesAsync();

        var sala = new Sala
        {
            CinemaId = cinema.Id,
            NumeroProgressivo = 1,
            TipoSala = TipoSala.DueD,
            Nome = "Sala 1",
            Supplemento = 0,
            IsAttiva = true
        };
        db.Sale.Add(sala);
        await db.SaveChangesAsync();

        for (int i = 1; i <= seatCount; i++)
        {
            db.SalaPosti.Add(new SalaPosto
            {
                SalaId = sala.Id,
                Settore = "PLATEA",
                Fila = 1,
                Numero = i,
                IsAttivo = true
            });
        }
        await db.SaveChangesAsync();

        var regista = new Regista { Nome = "Test", Cognome = "Regista" };
        db.Registi.Add(regista);
        await db.SaveChangesAsync();

        var film = new Film
        {
            Titolo = "Film Test",
            Durata = 120,
            RegistaId = regista.Id,
            DataProduzione = new DateTime(2024, 1, 1)
        };
        db.Films.Add(film);
        await db.SaveChangesAsync();

        var user1 = new User
        {
            Email = "user1@checkout.com",
            NormalizedEmail = "USER1@CHECKOUT.COM",
            PasswordHash = "hash",
            Nome = "User",
            Cognome = "One",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow,
            CreditoResiduo = 0
        };
        db.Users.Add(user1);

        var user2 = new User
        {
            Email = "user2@checkout.com",
            NormalizedEmail = "USER2@CHECKOUT.COM",
            PasswordHash = "hash",
            Nome = "User",
            Cognome = "Two",
            Ruolo = UserRole.User,
            DataRegistrazione = DateTime.UtcNow,
            CreditoResiduo = 0
        };
        db.Users.Add(user2);
        await db.SaveChangesAsync();

        var show = new Show
        {
            CinemaId = cinema.Id,
            SalaId = sala.Id,
            FilmId = film.Id,
            StartAtUtc = DateTime.UtcNow.AddHours(1),
            DurataMinutiSnapshot = 120,
            PrezzoBase = 10,
            SupplementoSala = 0,
            IsPublished = isPublished,
            PublishAtUtc = isPublished ? null : DateTime.UtcNow.AddDays(1)
        };
        db.Shows.Add(show);
        await db.SaveChangesAsync();
    }
}
