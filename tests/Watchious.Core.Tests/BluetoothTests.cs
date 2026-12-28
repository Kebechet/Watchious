using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Bluetooth;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class BluetoothTests : IDisposable
{
    private const string Id = "C0:FF:EE:00:00:01";

    private static readonly Guid Service = BluetoothUuid.Create(0x180D);
    private static readonly Guid Reading = BluetoothUuid.Create(0x2A38);
    private static readonly Guid Changing = BluetoothUuid.Create(0x2A37);
    private static readonly Guid Command = BluetoothUuid.Create(0x2A39);
    private static readonly Guid QuickCommand = BluetoothUuid.Create(0x2A3A);

    private readonly FakeBackend _backend = new();
    private readonly FakePermissions _permissions = new();
    private readonly BluetoothService _bluetooth;
    private readonly List<FoundBluetoothDevice> _found = [];
    private readonly List<BluetoothValue> _values = [];
    private int _disconnections;

    public BluetoothTests()
    {
        _bluetooth = new BluetoothService(_backend, _permissions, TestWatchEvents.Unguarded);
        _bluetooth.DeviceFound += OnFound;
    }

    public void Dispose()
    {
        _bluetooth.DeviceFound -= OnFound;
        _bluetooth.Dispose();
    }

    [Fact]
    public void StandardNumber_BecomesTheWholeId()
    {
        // Act & Assert
        BluetoothUuid.Create(0x180D).ShouldBe(new Guid("0000180d-0000-1000-8000-00805f9b34fb"));
    }

    [Fact]
    public async Task Search_PassesItsServicesOn()
    {
        // Act
        await _bluetooth.StartScanAsync([Service]);

        // Assert
        _backend.Services.ShouldBe([Service]);
        _bluetooth.IsScanning.ShouldBeTrue();
        _permissions.Asked.ShouldBe([typeof(Permissions.Bluetooth)]);
    }

    [Fact]
    public async Task Device_IsToldAgainOnlyWithSomethingNew()
    {
        // Arrange
        await _bluetooth.StartScanAsync();

        // Act
        _backend.Find(null);
        _backend.Find(null);
        _backend.Find("Strap");
        _backend.Find(null);
        _backend.Find(null, Service);
        _backend.Find("Strap");

        // Assert
        _found.Select(device => (device.Name, device.Services.Count)).ShouldBe([(null, 0), ("Strap", 0), ("Strap", 1)]);
    }

    [Fact]
    public async Task Search_TellsNothingAfterItsEnd_AndEverythingAgainInTheNextOne()
    {
        // Arrange
        await _bluetooth.StartScanAsync();
        var first = _backend.Found!;
        _backend.Find("Strap");

        // Act
        _bluetooth.StopScan();
        first(new FoundBluetoothDevice("other", "Late", -50, []));
        await _bluetooth.StartScanAsync();
        first(new FoundBluetoothDevice("other", "Later", -50, []));
        _backend.Find("Strap");

        // Assert
        _found.Select(device => device.Name).ShouldBe(["Strap", "Strap"]);
        _backend.Calls.ShouldBe(["scan", "stop", "scan"]);
    }

    [Fact]
    public async Task SecondSearch_IsRefused()
    {
        // Arrange
        await _bluetooth.StartScanAsync();

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() => _bluetooth.StartScanAsync());
        _bluetooth.IsScanning.ShouldBeTrue();
    }

    [Fact]
    public async Task PageThatIsLeftDuringTheQuestion_DoesNotSearch()
    {
        // Arrange
        _permissions.Question = new TaskCompletionSource<PermissionStatus>();
        var search = _bluetooth.StartScanAsync();

        // Act
        _bluetooth.StopScan();
        _permissions.Question.SetResult(PermissionStatus.Granted);
        await search;

        // Assert
        _backend.Calls.ShouldBe(["stop"]);
        _bluetooth.IsScanning.ShouldBeFalse();
    }

    [Fact]
    public async Task RefusalOfAnEarlierSearch_DoesNotEndTheNextOne()
    {
        // Arrange
        var question = new TaskCompletionSource<PermissionStatus>();
        _permissions.Question = question;
        var earlier = _bluetooth.StartScanAsync();
        _bluetooth.StopScan();
        _permissions.Question = null;
        await _bluetooth.StartScanAsync();

        // Act
        question.SetResult(PermissionStatus.Denied);

        // Assert
        await Should.ThrowAsync<PermissionException>(() => earlier);
        _bluetooth.IsScanning.ShouldBeTrue();
    }

    [Fact]
    public async Task Refusal_EndsTheSearch()
    {
        // Arrange
        _permissions.Answers[typeof(Permissions.Bluetooth)] = PermissionStatus.Denied;

        // Act & Assert
        await Should.ThrowAsync<PermissionException>(() => _bluetooth.StartScanAsync());
        await Should.ThrowAsync<PermissionException>(() => _bluetooth.ConnectAsync(Id));
        _bluetooth.IsScanning.ShouldBeFalse();
        _backend.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task WearOS3_NeedsTheLocationToo()
    {
        // Arrange
        _backend.NeedsLocation = true;
        _permissions.Answers[typeof(Permissions.LocationWhenInUse)] = PermissionStatus.Denied;

        // Act
        var error = await Should.ThrowAsync<PermissionException>(() => _bluetooth.StartScanAsync());

        // Assert
        error.Message.ShouldContain("location");
        _permissions.Asked.ShouldBe([typeof(Permissions.Bluetooth), typeof(Permissions.LocationWhenInUse)]);
    }

    [Fact]
    public async Task TurnedOff_IsToldAsSuch()
    {
        // Arrange
        _backend.IsOn = false;

        // Act & Assert
        await Should.ThrowAsync<FeatureNotEnabledException>(() => _bluetooth.StartScanAsync());
        await Should.ThrowAsync<FeatureNotEnabledException>(() => _bluetooth.ConnectAsync(Id));
        _bluetooth.IsScanning.ShouldBeFalse();
    }

    [Fact]
    public async Task WatchWithoutBluetooth_AsksNobody()
    {
        // Arrange
        _backend.IsSupported = false;

        // Act & Assert
        await Should.ThrowAsync<FeatureNotSupportedException>(() => _bluetooth.StartScanAsync());
        await Should.ThrowAsync<FeatureNotSupportedException>(() => _bluetooth.ConnectAsync(Id));
        _permissions.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task ConnectedDevice_TellsWhatItHas()
    {
        // Act
        using var device = await ConnectAsync();

        // Assert
        device.Id.ShouldBe(Id);
        device.Name.ShouldBe("Strap");
        device.IsConnected.ShouldBeTrue();
        device.LongestWriteWithoutResponse.ShouldBe(4);
        device.Characteristics.Select(characteristic => characteristic.Id).ShouldBe([Reading, Changing, Command, QuickCommand]);
    }

    [Fact]
    public async Task WriteWithoutResponse_IsNotLongerThanAValueCanBe()
    {
        // Arrange
        using var device = await ConnectAsync();

        // Act
        // What a message of 517 bytes has room for, the longest that Android agrees on.
        _backend.Link!.LongestWriteWithoutResponse = 514;

        // Assert
        device.LongestWriteWithoutResponse.ShouldBe(512);
    }

    [Fact]
    public async Task SecondConnectionToTheSameDevice_IsRefusedUntilTheFirstEnds()
    {
        // Arrange
        var device = await ConnectAsync();

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() => _bluetooth.ConnectAsync(Id));
        device.Dispose();
        using var again = await _bluetooth.ConnectAsync(Id, TestContext.Current.CancellationToken);
        again.IsConnected.ShouldBeTrue();
        device.Dispose();
        await Should.ThrowAsync<InvalidOperationException>(() => _bluetooth.ConnectAsync(Id));
    }

    [Fact]
    public async Task WaitingForADevice_CanBeCancelledAndTriedAgain()
    {
        // Arrange
        using var patience = new CancellationTokenSource();
        _backend.Near = new TaskCompletionSource();
        var connecting = _bluetooth.ConnectAsync(Id, patience.Token);

        // Act
        await patience.CancelAsync();

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(() => connecting);
        _backend.Near = null;
        using var device = await _bluetooth.ConnectAsync(Id, TestContext.Current.CancellationToken);
        device.IsConnected.ShouldBeTrue();
    }

    [Fact]
    public async Task ConnectionThatEndsAtOnce_IsNoConnection()
    {
        // Arrange
        _backend.EndsAtOnce = true;

        // Act & Assert
        await Should.ThrowAsync<IOException>(() => _bluetooth.ConnectAsync(Id));
        _backend.EndsAtOnce = false;
        using var device = await _bluetooth.ConnectAsync(Id, TestContext.Current.CancellationToken);
        device.IsConnected.ShouldBeTrue();
    }

    [Fact]
    public async Task Value_IsRead()
    {
        // Arrange
        using var device = await ConnectAsync();

        // Act
        var value = await device.ReadAsync(Service, Reading, TestContext.Current.CancellationToken);

        // Assert
        value.ShouldBe([1, 2, 3]);
    }

    [Theory]
    [InlineData(0x2A39, true, true)]
    [InlineData(0x2A39, false, true)]
    [InlineData(0x2A3A, true, false)]
    [InlineData(0x2A3A, false, false)]
    public async Task Write_TakesTheWayThatTheCharacteristicHas(int characteristic, bool withResponse, bool expected)
    {
        // Arrange
        using var device = await ConnectAsync();

        // Act
        await device.WriteAsync(Service, BluetoothUuid.Create((ushort)characteristic), [7], withResponse, TestContext.Current.CancellationToken);

        // Assert
        _backend.Link!.Calls.ShouldBe([$"write 1 {expected}"]);
    }

    [Fact]
    public async Task ValueThatIsTooLong_IsRefused()
    {
        // Arrange
        using var device = await ConnectAsync();

        // Act
        await device.WriteAsync(Service, Command, new byte[512], cancellationToken: TestContext.Current.CancellationToken);
        await device.WriteAsync(Service, QuickCommand, new byte[4], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await Should.ThrowAsync<ArgumentException>(() => device.WriteAsync(Service, Command, new byte[513]));
        await Should.ThrowAsync<ArgumentException>(() => device.WriteAsync(Service, QuickCommand, new byte[5]));
        _backend.Link!.Calls.ShouldBe(["write 512 True", "write 4 False"]);
    }

    [Fact]
    public async Task WhatTheDeviceCannotDo_IsRefused()
    {
        // Arrange
        using var device = await ConnectAsync();

        // Act & Assert
        await Should.ThrowAsync<ArgumentException>(() => device.ReadAsync(Service, Changing));
        await Should.ThrowAsync<ArgumentException>(() => device.WriteAsync(Service, Reading, [1]));
        await Should.ThrowAsync<ArgumentException>(() => device.SubscribeAsync(Service, Reading));
        await Should.ThrowAsync<ArgumentException>(() => device.ReadAsync(Reading, Reading));
        _backend.Link!.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Subscription_TellsNewValues()
    {
        // Arrange
        using var device = await ConnectAsync();
        device.ValueChanged += OnValue;

        // Act
        await device.SubscribeAsync(Service, Changing, TestContext.Current.CancellationToken);
        _backend.Listener!.OnValue(new BluetoothValue(Service, Changing, [5]));
        await device.UnsubscribeAsync(Service, Changing, TestContext.Current.CancellationToken);

        // Assert
        _values.ShouldHaveSingleItem().Value.ShouldBe([5]);
        _backend.Link!.Calls.ShouldBe(["subscribe True", "subscribe False"]);
        device.ValueChanged -= OnValue;
    }

    [Fact]
    public async Task Operations_RunOneAfterTheOther()
    {
        // Arrange
        using var device = await ConnectAsync();
        var link = _backend.Link!;
        link.Answer = new TaskCompletionSource();

        // Act
        var reading = device.ReadAsync(Service, Reading, TestContext.Current.CancellationToken);
        var writing = device.WriteAsync(Service, Command, [1], cancellationToken: TestContext.Current.CancellationToken);
        string[] before = [.. link.Calls];
        link.Answer.SetResult();
        await Task.WhenAll(reading, writing);

        // Assert
        before.ShouldBe(["read"]);
        link.Calls.ShouldBe(["read", "write 1 True"]);
    }

    [Fact]
    public async Task CancelledOperation_KeepsItsTurnUntilTheDeviceAnswers()
    {
        // Arrange
        using var device = await ConnectAsync();
        using var patience = new CancellationTokenSource();
        var link = _backend.Link!;
        link.Answer = new TaskCompletionSource();
        var reading = device.ReadAsync(Service, Reading, patience.Token);

        // Act
        await patience.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => reading);
        var writing = device.WriteAsync(Service, Command, [1], cancellationToken: TestContext.Current.CancellationToken);
        string[] before = [.. link.Calls];
        link.Answer.SetResult();
        await writing;

        // Assert
        before.ShouldBe(["read"]);
        link.Calls.ShouldBe(["read", "write 1 True"]);
    }

    [Fact]
    public async Task LostDevice_EndsWhatWaitsForIt()
    {
        // Arrange
        using var device = await ConnectAsync();
        device.Disconnected += OnDisconnected;
        device.ValueChanged += OnValue;
        _backend.Link!.Answer = new TaskCompletionSource();
        var reading = device.ReadAsync(Service, Reading, TestContext.Current.CancellationToken);
        var writing = device.WriteAsync(Service, Command, [1], cancellationToken: TestContext.Current.CancellationToken);

        // Act
        _backend.Listener!.OnDisconnected();
        _backend.Listener.OnDisconnected();
        _backend.Listener.OnValue(new BluetoothValue(Service, Changing, [5]));

        // Assert
        await Should.ThrowAsync<IOException>(() => reading);
        await Should.ThrowAsync<IOException>(() => writing);
        await Should.ThrowAsync<IOException>(() => device.ReadAsync(Service, Reading));
        device.IsConnected.ShouldBeFalse();
        _disconnections.ShouldBe(1);
        _values.ShouldBeEmpty();
        using var again = await _bluetooth.ConnectAsync(Id, TestContext.Current.CancellationToken);
        again.IsConnected.ShouldBeTrue();
        device.Disconnected -= OnDisconnected;
        device.ValueChanged -= OnValue;
    }

    [Fact]
    public async Task DisposedDevice_IsDisconnectedSilently()
    {
        // Arrange
        var device = await ConnectAsync();
        device.Disconnected += OnDisconnected;

        // Act
        device.Dispose();
        device.Dispose();

        // Assert
        _backend.Link!.Calls.ShouldBe(["disconnect"]);
        device.IsConnected.ShouldBeFalse();
        _disconnections.ShouldBe(0);
        await Should.ThrowAsync<IOException>(() => device.ReadAsync(Service, Reading));
        device.Disconnected -= OnDisconnected;
    }

    [Fact]
    public async Task AppThatEnds_LeavesNoSearchAndNoConnection()
    {
        // Arrange
        await _bluetooth.StartScanAsync();
        var device = await ConnectAsync();

        // Act
        _bluetooth.Dispose();

        // Assert
        _backend.Calls.ShouldBe(["scan", "stop"]);
        device.IsConnected.ShouldBeFalse();
        _backend.Link!.Calls.ShouldBe(["disconnect"]);
    }

    [Theory]
    [InlineData(0x00, BluetoothOperations.None)]
    [InlineData(0x02, BluetoothOperations.Read)]
    [InlineData(0x0C, BluetoothOperations.Write | BluetoothOperations.WriteWithoutResponse)]
    [InlineData(0x10, BluetoothOperations.Subscribe)]
    [InlineData(0x22, BluetoothOperations.Read | BluetoothOperations.Subscribe)]
    // Broadcast, a signed write and more properties, which IBluetoothDevice has nothing for.
    [InlineData(0xC1, BluetoothOperations.None)]
    public void PropertiesOfACharacteristic_BecomeOperations(int properties, BluetoothOperations expected)
    {
        // Act & Assert
        GattProperties.ToOperations(properties).ShouldBe(expected);
    }

    [Fact]
    public void ApplesEvents_AreRead()
    {
        // Act
        var found = AppleBluetoothMessages.ReadEvent(
            """{"device":"A1","name":"Strap","signal":-61,"services":["0000180D-0000-1000-8000-00805F9B34FB"]}""");
        var value = AppleBluetoothMessages.ReadEvent(
            """{"device":"A1","service":"0000180D-0000-1000-8000-00805F9B34FB","characteristic":"00002A37-0000-1000-8000-00805F9B34FB","value":"AEg="}""");
        var gone = AppleBluetoothMessages.ReadEvent("""{"device":"A1"}""");

        // Assert
        found.Found.ShouldNotBeNull();
        (found.Found.Id, found.Found.Name, found.Found.SignalStrength).ShouldBe(("A1", "Strap", -61));
        found.Found.Services.ShouldBe([Service]);
        value.Found.ShouldBeNull();
        value.NewValue.ShouldNotBeNull();
        (value.NewValue.Service, value.NewValue.Characteristic).ShouldBe((Service, Changing));
        value.NewValue.Value.ShouldBe([0, 72]);
        (gone.Found, gone.NewValue).ShouldBe((null, null));
    }

    [Fact]
    public void ApplesConnection_IsRead()
    {
        // Act
        var connection = AppleBluetoothMessages.ReadConnection(
            """{"longestWrite":182,"characteristics":[{"service":"0000180D-0000-1000-8000-00805F9B34FB","id":"00002A37-0000-1000-8000-00805F9B34FB","properties":16}]}""");

        // Assert
        connection.Name.ShouldBeNull();
        connection.LongestWrite.ShouldBe(182);
        connection.Characteristics.ShouldBe([new AppleBluetoothCharacteristic(Service, Changing, 16)]);
    }

    private Task<IBluetoothDevice> ConnectAsync()
    {
        return _bluetooth.ConnectAsync(Id, TestContext.Current.CancellationToken);
    }

    private void OnFound(object? sender, FoundBluetoothDevice device)
    {
        _found.Add(device);
    }

    private void OnValue(object? sender, BluetoothValue value)
    {
        _values.Add(value);
    }

    private void OnDisconnected(object? sender, EventArgs e)
    {
        _disconnections++;
    }

    private sealed class FakePermissions : IPermissions
    {
        public List<Type> Asked { get; } = [];

        public Dictionary<Type, PermissionStatus> Answers { get; } = [];

        public TaskCompletionSource<PermissionStatus>? Question { get; set; }

        public Task<PermissionStatus> CheckStatusAsync<TPermission>()
            where TPermission : Permissions.BasePermission, new()
        {
            return Task.FromResult(PermissionStatus.Unknown);
        }

        public Task<PermissionStatus> RequestAsync<TPermission>()
            where TPermission : Permissions.BasePermission, new()
        {
            Asked.Add(typeof(TPermission));
            return Question?.Task ?? Task.FromResult(Answers.GetValueOrDefault(typeof(TPermission), PermissionStatus.Granted));
        }

        public bool ShouldShowRationale<TPermission>()
            where TPermission : Permissions.BasePermission, new()
        {
            return false;
        }
    }

    private sealed class FakeBackend : IBluetoothBackend
    {
        public List<string> Calls { get; } = [];

        public IReadOnlyCollection<Guid> Services { get; private set; } = [];

        public Action<FoundBluetoothDevice>? Found { get; private set; }

        public IBluetoothListener? Listener { get; private set; }

        public FakeLink? Link { get; private set; }

        // Not near until it is completed.
        public TaskCompletionSource? Near { get; set; }

        public bool EndsAtOnce { get; set; }

        public bool IsOn { get; set; } = true;

        public bool IsSupported { get; set; } = true;

        public bool NeedsLocation { get; set; }

        public Task<bool> IsOnAsync()
        {
            return Task.FromResult(IsOn);
        }

        public void StartScan(IReadOnlyCollection<Guid> services, Action<FoundBluetoothDevice> found)
        {
            Calls.Add("scan");
            Services = services;
            Found = found;
        }

        public void StopScan()
        {
            Calls.Add("stop");
        }

        public void Find(string? name, params Guid[] services)
        {
            Found!(new FoundBluetoothDevice(Id, name, -60, services));
        }

        public async Task<IBluetoothLink> ConnectAsync(string id, IBluetoothListener listener, CancellationToken cancellationToken)
        {
            await (Near?.Task ?? Task.CompletedTask).WaitAsync(cancellationToken);
            Listener = listener;
            Link = new FakeLink();
            if (EndsAtOnce)
            {
                listener.OnDisconnected();
            }

            return Link;
        }
    }

    private sealed class FakeLink : IBluetoothLink
    {
        public List<string> Calls { get; } = [];

        // Of the device, which answers at once without it.
        public TaskCompletionSource? Answer { get; set; }

        public string? Name => "Strap";

        public IReadOnlyList<BluetoothCharacteristic> Characteristics { get; } =
        [
            new(Service, Reading, BluetoothOperations.Read),
            new(Service, Changing, BluetoothOperations.Subscribe),
            new(Service, Command, BluetoothOperations.Write),
            new(Service, QuickCommand, BluetoothOperations.WriteWithoutResponse),
        ];

        public int LongestWriteWithoutResponse { get; set; } = 4;

        public async Task<byte[]> ReadAsync(Guid service, Guid characteristic)
        {
            await CallAsync("read");
            return [1, 2, 3];
        }

        public Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse)
        {
            return CallAsync($"write {value.Length} {withResponse}");
        }

        public Task SetSubscribedAsync(Guid service, Guid characteristic, bool isSubscribed)
        {
            return CallAsync($"subscribe {isSubscribed}");
        }

        public void Disconnect()
        {
            Calls.Add("disconnect");
        }

        private Task CallAsync(string call)
        {
            Calls.Add(call);
            return Answer?.Task ?? Task.CompletedTask;
        }
    }
}
