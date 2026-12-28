using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace NomadIIS.Services;

public sealed class ParentProcessWatchdogService : BackgroundService
{
	private readonly ILogger<ParentProcessWatchdogService> _logger;
	private readonly IHostApplicationLifetime _appLifetime;
	private readonly int? _parentPid;

	public ParentProcessWatchdogService ( ILogger<ParentProcessWatchdogService> logger, IHostApplicationLifetime appLifetime )
	{
		_logger = logger;
		_appLifetime = appLifetime;

		using var currentProcess = Process.GetCurrentProcess();
		_parentPid = NativeFunctions.GetParentProcessId( currentProcess );
	}

	protected override async Task ExecuteAsync ( CancellationToken stoppingToken )
	{
		if ( _parentPid is null || _parentPid <= 0 )
		{
			_logger.LogWarning( "Parent-process watchdog could not determine parent PID. Watchdog is disabled." );
			return;
		}

		_logger.LogInformation( "Parent-process watchdog started. Monitoring parent PID {ParentPid}.", _parentPid );

		while ( !stoppingToken.IsCancellationRequested )
		{
			try
			{
				if ( !IsProcessAlive( _parentPid.Value ) )
				{
					_logger.LogWarning( "Parent process PID {ParentPid} is no longer running. Stopping plugin process.", _parentPid );
					_appLifetime.StopApplication();
					return;
				}
			}
			catch ( Exception ex )
			{
				_logger.LogWarning( ex, "Parent-process watchdog check failed." );
			}

			await Task.Delay( TimeSpan.FromSeconds( 2 ), stoppingToken );
		}
	}

	private static bool IsProcessAlive ( int pid )
	{
		try
		{
			using var process = Process.GetProcessById( pid );
			return !process.HasExited;
		}
		catch ( ArgumentException )
		{
			return false;
		}
		catch ( InvalidOperationException )
		{
			return false;
		}
	}
}
