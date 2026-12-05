using System.Collections.Concurrent;
using Shared.Messaging;

namespace Experiments
{
    /// <summary>Random numbers shared by parallel tasks. The decisions are reproducible, the interleaving of the tasks is not.</summary>
    public sealed class Chance(int seed)
    {
        private readonly Random _random = new(seed);
        public bool Happens(double probability) { lock (_random) return _random.NextDouble() < probability; }
        public int Next(int max) { lock (_random) return _random.Next(max); }
    }

    /// <summary>
    /// A message broker with delays. It never loses an accepted message (like RabbitMQ with confirms), but may
    /// deliver it twice and out of order. Failed processing is repeated. Each receiver handles one message at a time.
    /// </summary>
    public sealed class Network(Chance chance, double faultProbability)
    {
        private const int MaxDelayMs = 150;
        private const int MaxDeliveries = 10;
        private readonly ConcurrentDictionary<string, (Func<MessageEnvelope, Task> Handle, SemaphoreSlim Gate)> _receivers = new();
        private int _inFlight;
        private int _dead;

        public int Dead => _dead;
        public bool IsIdle => Volatile.Read(ref _inFlight) == 0;

        public void Connect(string receiver, Func<MessageEnvelope, Task> handle) => _receivers[receiver] = (handle, new SemaphoreSlim(1, 1));

        public void Send(string receiver, MessageEnvelope message)
        {
            Deliver(receiver, message, chance.Next(MaxDelayMs));
            // The receiver has processed the message, but died before acknowledging it.
            if (chance.Happens(faultProbability)) Deliver(receiver, message, chance.Next(3 * MaxDelayMs));
        }

        private void Deliver(string receiver, MessageEnvelope message, int delay)
        {
            Interlocked.Increment(ref _inFlight);

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delay);
                    var (handle, gate) = _receivers[receiver];

                    for (var attempt = 1; ; attempt++)
                    {
                        await gate.WaitAsync();
                        try { await handle(message); return; }
                        catch (Exception) when (attempt < MaxDeliveries) { }
                        catch (Exception) { Interlocked.Increment(ref _dead); return; }
                        finally { gate.Release(); }

                        await Task.Delay(50 * attempt);
                    }
                }
                finally { Interlocked.Decrement(ref _inFlight); }
            });
        }
    }
}
