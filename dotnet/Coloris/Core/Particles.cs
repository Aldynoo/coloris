namespace Coloris.Core;

public sealed class Particle
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Vx { get; set; }
    public double Vy { get; set; }
    public double Life { get; set; }
    public double Max { get; set; }
    public ColorId Color { get; set; }
    public double Size { get; set; }
}

public sealed class ParticleSystem
{
    public List<Particle> Particles { get; } = [];

    public void Burst(double x, double y, ColorId color, int count = 8)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = Random.Shared.NextDouble() * Math.PI * 2;
            var speed = 40 + Random.Shared.NextDouble() * 120;
            Particles.Add(new Particle
            {
                X = x,
                Y = y,
                Vx = Math.Cos(angle) * speed,
                Vy = Math.Sin(angle) * speed - 40,
                Life = 0,
                Max = 350 + Random.Shared.NextDouble() * 250,
                Color = color,
                Size = 2 + Random.Shared.NextDouble() * 3,
            });
        }
    }

    public void Update(double dt)
    {
        for (var i = Particles.Count - 1; i >= 0; i--)
        {
            var particle = Particles[i];
            particle.Life += dt;
            if (particle.Life >= particle.Max)
            {
                Particles.RemoveAt(i);
                continue;
            }

            particle.X += particle.Vx * dt / 1000;
            particle.Y += particle.Vy * dt / 1000;
            particle.Vy += 280 * (dt / 1000);
        }
    }

    public void Clear() => Particles.Clear();
}
