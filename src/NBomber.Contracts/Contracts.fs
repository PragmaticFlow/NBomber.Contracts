namespace NBomber.Contracts

open System
open System.Collections.Generic
open System.Linq.Expressions
open System.Runtime.CompilerServices
open System.Runtime.InteropServices
open System.Threading
open System.Threading.Tasks
open Serilog
open Microsoft.Extensions.Configuration
open NBomber.Contracts.Stats
open NBomber.Contracts.Metrics

/// This exception can be used in cases where a scenario iteration should be excluded from measurement.
/// This is commonly used for terminating PUSH scenarios that are still waiting for a response, even though the scenario has already been completed.
exception IgnoreMeasurementException

/// Represents a generic NBomber response interface.
type IResponse =
    /// Gets StatusCode, which typically represents the HTTP status code (e.g., "200", "404") or any application-specific status indicator.
    abstract StatusCode: string
    /// Boolean flag indicating if the response contains an error. `true` if the response is an error; `false` if the response is successful.
    abstract IsError: bool
    /// Size of the response in bytes. Helpful in tracking response size for performance analysis.
    abstract SizeBytes: int64
    /// Specifies a custom latency to override the original response latency. This is useful in scenarios where the operation's latency needs to be measured in a custom manner.
    abstract CustomLatencyMs: float
    /// Message associated with the response, often used to provide a human-readable description of the response or error details if `IsError` is true.
    abstract Message: string     

/// Represents a generic NBomber response type.
type Response<'T> = {
    /// Gets StatusCode, which typically represents the HTTP status code (e.g., "200", "404") or any application-specific status indicator.
    StatusCode: string
    /// Boolean flag indicating if the response contains an error. `true` if the response is an error; `false` if the response is successful.
    IsError: bool
    /// Size of the response in bytes. Helpful in tracking response size for performance analysis.
    SizeBytes: int64
    /// Specifies a custom latency to override the original response latency. This is useful in scenarios where the operation's latency needs to be measured in a custom manner.  
    CustomLatencyMs: float
    /// Message associated with the response, often used to provide a human-readable description of the response or error details if `IsError` is true.
    Message: string
    /// Optional payload. It will contain `Some(value)` if there is a payload, or `None` if absent.
    Payload: 'T option
}
with
    interface IResponse with        
        member this.StatusCode = this.StatusCode
        member this.IsError = this.IsError
        member this.SizeBytes = this.SizeBytes
        member this.CustomLatencyMs = this.CustomLatencyMs
        member this.Message = this.Message
        
type ScenarioOperation =
    | Init = 0
    | Clean = 1
    | WarmUp = 2
    | Bombing = 3

/// Represents information about a scenario instance, including unique identifiers, operation details, etc.
type ScenarioInfo = {
    /// Gets the current scenario thread id.
    /// You can use it as correlation id.
    [<Obsolete("Please use InstanceId instead")>] ThreadId: string
    [<Obsolete("Please use InstanceNumber instead")>] ThreadNumber: int
    
    /// Unique identifier for the scenario instance. This can be used as a correlation ID to distinguish between different instances.
    InstanceId: string    
    /// A unique, sequential number for each scenario instance. Serves as a simple integer identifier for instances of the scenario.
    InstanceNumber: int    
    /// The name of the scenario.
    ScenarioName: string    
    /// The planned duration of the scenario.
    ScenarioDuration: TimeSpan
    /// Provides information about the type of the current operation within the scenario.
    /// It can be: WarmUp or Bombing.
    ScenarioOperation: ScenarioOperation
    /// Scenario tags (e.g., env=prod, team=payments).
    Tags: IReadOnlyDictionary<string,string>
}

type IBaseContext =
    /// Gets current test info. 
    abstract TestInfo: TestInfo
    /// Gets current node info.
    abstract GetNodeInfo: unit -> NodeInfo
    /// NBomber's logger.
    abstract Logger: ILogger
    /// Registers a counter metric.
    abstract RegisterMetric: counter:ICounter -> unit
    /// Registers a gauge metric.
    abstract RegisterMetric: gauge:IGauge -> unit
    /// <summary>
    /// Stops the specified scenario by name.
    /// In cluster mode, the scenario will be stopped across all nodes.
    /// </summary>
    /// <param name="scenarioName">The name of the scenario to stop.</param>
    /// <param name="reason">A descriptive reason for stopping the scenario.</param>
    abstract StopScenario: scenarioName:string * reason:string -> unit    
    /// <summary>
    /// Stops all running scenarios and terminates the current test session.
    /// In cluster mode, this command is propagated to all nodes.
    /// </summary>
    /// <param name="reason">A descriptive reason for stopping the test.</param>
    abstract StopCurrentTest: reason:string -> unit   
    

/// Represents the execution context of the currently running scenario in NBomber.
/// Provides utilities to access test metadata, scenario-specific data, logging,
/// and control over test execution such as stopping scenarios dynamically.
type IScenarioContext =    
    /// Gets metadata about the current test session (e.g., test suite, test name, session ID).    
    abstract TestInfo: TestInfo    
    /// Gets metadata about the scenario being executed (e.g., scenario name, duration, thread count).
    abstract ScenarioInfo: ScenarioInfo    
    /// Gets information about the current NBomber node, including node type (Coordinator, Agent, or SingleNode).    
    abstract NodeInfo: NodeInfo
    /// Provides a structured logger for writing scenario-specific log messages.
    abstract Logger: ILogger    
    /// Represents the sequential invocation number of the Scenario.
    /// The value starts at 1 and increments for each new invocation.
    /// The counter is maintained per node and is not synchronized across a cluster.
    abstract InvocationNumber: int64    
    /// A temporary, in-memory dictionary for storing data during a single scenario iteration.
    /// The data is cleared automatically after each iteration.
    /// Useful for sharing data between steps within the same iteration.
    abstract Data: Dictionary<string,obj>    
    /// A dictionary for storing data across the entire lifecycle of the scenario instance.
    /// Useful for simulating virtual user state, user session data, etc. 
    abstract ScenarioInstanceData: Dictionary<string,obj>    
    /// <summary>
    /// Provides a cancellation token that indicates if the scenario execution has been canceled or finished.
    /// You can observe <c>IsCancellationRequested</c> to react to cancellation requests.
    /// </summary>
    abstract ScenarioCancellationToken: CancellationToken
    /// <summary>
    /// Provides a .NET <c>System.Random</c> instance for introducing random behavior within scenarios.
    /// </summary> 
    abstract Random: Random    
    /// <summary>
    /// Stops the specified scenario by name.
    /// In cluster mode, the scenario will be stopped across all nodes.
    /// </summary>
    /// <param name="scenarioName">The name of the scenario to stop.</param>
    /// <param name="reason">A descriptive reason for stopping the scenario.</param>
    abstract StopScenario: scenarioName:string * reason:string -> unit    
    /// <summary>
    /// Stops all running scenarios and terminates the current test session.
    /// In cluster mode, this command is propagated to all nodes.
    /// </summary>
    /// <param name="reason">A descriptive reason for stopping the test.</param>
    abstract StopCurrentTest: reason:string -> unit    
    /// <summary>
    /// Returns the elapsed time since the scenario timer started.
    /// Useful for time-based control or custom metrics.
    /// </summary>
    /// <returns>The current elapsed time as a <c>TimeSpan</c>.</returns>  
    abstract GetScenarioTimerTime: unit -> TimeSpan

/// Represents a partition of a scenario in a distributed or clustered environment.
/// In the cluster mode, the Coordinator automatically assigns ScenarioPartition to each Agent that runs the same Scenario.
type ScenarioPartition = {    
    /// Gets scenario partition number in the cluster.    
    /// Each partition has a unique number that identifies its place in the cluster. 
    Number: int
    
    /// The total number of partitions for the Scenario within the cluster.
    /// Defines the total count of partitions, which allows each Agent to determine
    /// its scope and workload in relation to other partitions.
    Count: int
}
with
    [<CompiledName("Empty")>]
    static member empty = { Number = 1; Count = 1 }

/// Defines the context for initializing a scenario in NBomber.
/// Provides access to configuration, logging, cluster partitioning, and the ability to register custom metrics.
type IScenarioInitContext =
    /// Gets metadata about the current test session, including session ID, test suite, and test name.
    abstract TestInfo: TestInfo    
    /// Gets metadata about the scenario being initialized, such as name, duration, and concurrent copies.
    abstract ScenarioInfo: ScenarioInfo
    /// Gets information about the current NBomber node (e.g., role, node ID, processor count).
    /// Useful for customizing behavior depending on whether the node is a Coordinator, Agent, or SingleNode.
    abstract NodeInfo: NodeInfo    
    /// Gets scenario-level custom settings from the JSON configuration file.
    /// These settings are scoped to the current scenario and are defined in the config under the scenario's section.
    abstract CustomSettings: IConfiguration    
    /// Gets global-level custom settings from the JSON configuration file.
    /// These settings are shared across all scenarios and defined in the global config section.
    abstract GlobalCustomSettings: IConfiguration
    /// Gets the scenario's assigned partition within a cluster.
    /// In cluster mode, the Coordinator automatically assigns each Agent a partition of the scenario to execute. 
    abstract ScenarioPartition: ScenarioPartition
    /// Provides a logger instance for writing structured logs during scenario initialization.
    abstract Logger: ILogger    
    /// <summary>
    /// Registers a custom counter metric that will be tracked during scenario execution.
    /// Counter metrics can be used to track counts or events over time (e.g., number of logins).
    /// </summary>
    /// <param name="counter">The counter metric to register.</param>
    abstract RegisterMetric: counter:ICounter -> unit
    /// <summary>
    /// Registers a custom gauge metric that will be tracked during scenario execution.
    /// Gauge metrics are used to measure values at a specific point in time (e.g., CPU usage, queue size).
    /// </summary>
    /// <param name="gauge">The gauge metric to register.</param>
    abstract RegisterMetric: gauge:IGauge -> unit

/// Settings for a load simulation that controls the number of concurrent virtual users (Scenario instances) over a specified duration.
type VUsSimulation = {
    /// The number of virtual users (Scenario instances) running concurrently.
    VUs: int
    /// The duration of the load simulation.
    Duration: TimeSpan
}

/// Defines how virtual users (Scenario instances) arrive within each TimeUnit.
type ArrivalMode =
    /// Exactly Rate virtual users arrive per TimeUnit (default).
    | Uniform = 0
    /// Random arrivals with a mean of Rate per TimeUnit (a Poisson process):
    /// the number of arrivals per TimeUnit follows a Poisson distribution,
    /// and the arrival times within the TimeUnit are random.
    | Poisson = 1

/// Settings for a load simulation that controls the arrival rate of virtual users (Scenario instances) over a specified duration.
type RateSimulation = {
    /// The number of virtual users (Scenario instances) arriving per TimeUnit.
    /// With ArrivalMode.Poisson, it is the mean number of arrivals per TimeUnit.
    /// With RampingArrivalRate, it is the target rate at the end of the ramp.
    Rate: int
    /// The duration of the load simulation.
    Duration: TimeSpan
    /// Optional time interval that Rate applies to.
    /// The default value is 1 second.
    /// For example, Rate = 10 with TimeUnit = 1 second means that
    /// 10 virtual users arrive per second.
    TimeUnit: TimeSpan option
    /// Optional arrival mode. The default value is ArrivalMode.Uniform.
    /// ArrivalMode.Uniform: exactly Rate virtual users arrive per TimeUnit.
    /// ArrivalMode.Poisson: the number of arrivals per TimeUnit follows a Poisson distribution
    /// with a mean of Rate, and the arrival times are random.
    ArrivalMode: ArrivalMode option
}

/// Settings for a load simulation that controls a variable arrival rate of virtual users (Scenario instances) over a specified duration.
type RandomRateSimulation = {
    /// The minimum number of virtual users (Scenario instances) arriving per TimeUnit.
    MinRate: int
    /// The maximum number of virtual users (Scenario instances) arriving per TimeUnit.
    MaxRate: int
    /// The duration of the load simulation.
    Duration: TimeSpan
    /// Optional time interval that MinRate and MaxRate apply to.
    /// The default value is 1 second.
    /// For example, MinRate = 5 and MaxRate = 10 with TimeUnit = 1 second
    /// specifies an arrival rate ranging from 5 to 10 virtual users per second.
    TimeUnit: TimeSpan option
}

/// Settings for a load simulation in which a fixed number of virtual users (Scenario instances) share a total iteration count.
type TotalIterationsByVUsSimulation = {
    /// The number of virtual users (Scenario instances) running concurrently.
    VUs: int
    /// The total number of Scenario iterations shared by all virtual users.
    Iterations: int
}

/// Settings for a load simulation in which virtual users (Scenario instances) arrive at a specified rate until the total iteration count is reached.
type TotalIterationsByRateSimulation = {
    /// The number of virtual users (Scenario instances) arriving per TimeUnit.
    Rate: int
    /// The total number of Scenario iterations shared by all virtual users.
    Iterations: int
    /// Optional time interval that Rate applies to.
    /// The default value is 1 second.
    /// For example, Rate = 10 with TimeUnit = 1 second means that
    /// 10 virtual users arrive per second.
    TimeUnit: TimeSpan option
}

/// Settings for a load simulation in which each virtual user (Scenario instance) executes a fixed number of iterations.
type PerVUIterationsSimulation = {
    /// The number of virtual users (Scenario instances) running concurrently.
    VUs: int
    /// The number of Scenario iterations each virtual user executes.
    Iterations: int
}

/// <summary>
/// Represents a load simulation strategy used to configure virtual user concurrency or arrival rate in NBomber.
/// Load simulations define how virtual users are created and how their concurrency or arrival rate
/// changes over time, including constant load, ramping load, and variable arrival rates.
/// </summary>
/// <remarks>
/// For detailed guidance and examples, see the official documentation:
/// https://nbomber.com/docs/nbomber/load-simulation
/// </remarks>
type LoadSimulation =

    /// <summary>
    /// A fixed number of virtual users (Scenario instances) execute as many Scenario iterations as possible during the specified duration.
    /// Use this simulation if you need a specific number of virtual users to run for a certain amount of time.
    /// Each virtual user behaves like a long-running thread that runs continually (by specified duration) and will be destroyed when the current load simulation stops.
    /// This simulation type is typically used to test closed systems, where you control the
    /// number of concurrent users or client connections rather than their arrival rate.
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | ConstantVUs of VUsSimulation

    /// <summary>
    /// Increases or decreases the number of virtual users (Scenario instances) in a linear ramp over a specified duration.
    /// Use this simulation if you need the number of virtual users to ramp up or down during specific periods of time.
    /// Each virtual user behaves like a long-running thread that runs continually (by specified duration) and will be destroyed when the current load simulation stops.
    /// This simulation type is typically used to test closed systems, where you control the
    /// number of concurrent users or client connections rather than their arrival rate.
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | RampingVUs of VUsSimulation

    /// <summary>
    /// Keeps a constant (or mean, depending on params) arrival rate of virtual users (Scenario instances) during a given duration.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to maintain a constant rate of requests without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | ConstantArrivalRate of RateSimulation

    /// <summary>
    /// Increases or decreases the arrival rate (or mean arrival rate, depending on params) of virtual users (Scenario instances) in a linear ramp over a given duration.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to ramp the rate of requests up or down without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | RampingArrivalRate of RateSimulation

    /// <summary>
    /// Controls a random arrival rate (between MinRate and MaxRate) of virtual users (Scenario instances) during a given duration.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to maintain a random rate of requests without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | RandomArrivalRate of RandomRateSimulation

    /// <summary>
    /// A fixed number of virtual users (Scenario instances) execute Scenario iterations as fast as possible until the total number of iterations is completed.
    /// Use this simulation if you need a specific number of virtual users to complete a fixed total number of iterations.
    /// Each virtual user behaves like a long-running thread that runs continually (by specified duration) and will be destroyed when the current load simulation stops.
    /// The iteration count is shared across all virtual users.
    /// This simulation must be the last load simulation of the Scenario, and only Pause simulations can be placed before it (to delay the start).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | TotalIterationsByVUs of TotalIterationsByVUsSimulation

    /// <summary>
    /// Keeps a constant arrival rate of virtual users (Scenario instances) until the total number of iterations is executed.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to maintain a constant rate of requests and run a fixed number of iterations without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// This simulation must be the last load simulation of the Scenario, and only Pause simulations can be placed before it (to delay the start).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | TotalIterationsByRate of TotalIterationsByRateSimulation

    /// <summary>
    /// A fixed number of virtual users (Scenario instances) each execute exactly the specified number of Scenario iterations.
    /// Use this simulation if you need every virtual user to complete the same number of iterations.
    /// The total number of iterations is VUs * Iterations. A virtual user that finishes its iterations
    /// remains idle until all other virtual users have completed.
    /// This simulation must be the last load simulation of the Scenario, and only Pause simulations can be placed before it (to delay the start).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    | PerVUIterations of PerVUIterationsSimulation

    /// <summary>
    /// Increases or decreases the number of Scenario copies (virtual users) in a linear ramp over a specified duration.
    /// Use this simulation if you need the number of virtual users to ramp up or down during specific periods of time.
    /// Each virtual user behaves like a long-running thread that runs continually (by specified duration) and will be destroyed when the current load simulation stops.
    /// It is typically used to test closed systems, including databases and message brokers, where
    /// clients use a pool of persistent connections that are reused.
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="copies">The number of concurrent Scenario copies (virtual users).</param>
    /// <param name="during">The duration of the load simulation.</param>
    | [<Obsolete("Use RampingVUs instead.")>]
      RampingConstant of copies:int * during:TimeSpan
    
    /// <summary>
    /// A fixed number of Scenario copies (virtual users) execute as many Scenario iterations as possible during the specified duration.
    /// Use this simulation if you need a specific number of virtual users to run for a certain amount of time.
    /// Each virtual user behaves like a long-running thread that runs continually (by specified duration) and will be destroyed when the current load simulation stops.
    /// It is typically used to test closed systems, including databases and message brokers, where
    /// clients use a pool of persistent connections that are reused.
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="copies">The number of concurrent Scenario copies (virtual users).</param>
    /// <param name="during">The duration of the load simulation.</param>
    | [<Obsolete("Use ConstantVUs instead.")>]
      KeepConstant of copies:int * during:TimeSpan
    
    /// <summary>
    /// A fixed number of Scenario copies (virtual users) execute Scenario iterations as fast as possible until the total number of iterations is completed.
    /// Use this simulation if you need a specific number of virtual users to complete a fixed total number of iterations.
    /// It is typically used to test closed systems where you control the number of concurrent users
    /// or client connections. It can also be useful for testing databases and message brokers that
    /// use a pool of persistent connections.
    /// One use case is a quick performance test during the development cycle, allowing developers
    /// to check for performance regressions after making code changes.
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="copies">The number of concurrent Scenario copies (virtual users).</param>
    /// <param name="iterations">The total number of Scenario iterations to execute across all Scenario copies.</param>
    | [<Obsolete("Use TotalIterationsByVUs instead.")>]
      IterationsForConstant of copies:int * iterations:int
    
    /// <summary>
    /// Keeps a constant arrival rate of Scenario copies (virtual users) until the total number of iterations is executed.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to maintain a constant rate of requests and run a fixed number of iterations without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="rate">The number of Scenario copies injected per interval.</param>
    /// <param name="interval">The time interval over which the injection rate is applied.</param>
    /// <param name="iterations">The total number of Scenario iterations to execute across all Scenario copies.</param>
    | [<Obsolete("Use TotalIterationsByRate instead.")>]
      IterationsForInject of rate:int * interval:TimeSpan * iterations:int
    
    /// <summary>
    /// Increases or decreases the arrival rate of Scenario copies (virtual users) in a linear ramp over a given duration.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to ramp the rate of requests up or down without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="rate">The target number of Scenario copies injected per interval at the end of the ramp.</param>
    /// <param name="interval">The time interval over which the injection rate is applied.</param>
    /// <param name="during">The duration of the load simulation.</param>
    | [<Obsolete("Use RampingArrivalRate instead.")>]
      RampingInject of rate:int * interval:TimeSpan * during:TimeSpan
    
    /// <summary>
    /// Keeps a constant arrival rate of Scenario copies (virtual users) during a given duration.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to maintain a constant rate of requests without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="rate">The number of Scenario copies injected per interval.</param>
    /// <param name="interval">The time interval over which the injection rate is applied.</param>
    /// <param name="during">The duration of the load simulation.</param>
    | [<Obsolete("Use ConstantArrivalRate instead.")>]
      Inject of rate:int * interval:TimeSpan * during:TimeSpan
    
    /// <summary>
    /// Controls a random arrival rate (between minRate and maxRate) of Scenario copies (virtual users) during a given duration.
    /// Each virtual user behaves like a short-running thread that runs only once and then is destroyed.
    /// Use it when you want to maintain a random rate of requests without being affected by the performance of the system you load test.
    /// Usually, this simulation type is used to test open systems where you control the arrival rate of users (websites, HTTP API).
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="minRate">The minimum number of Scenario copies injected per interval.</param>
    /// <param name="maxRate">The maximum number of Scenario copies injected per interval.</param>
    /// <param name="interval">The time interval over which the injection rate is applied.</param>
    /// <param name="during">The duration of the load simulation.</param>
    | [<Obsolete("Use RandomArrivalRate instead.")>]
      InjectRandom of minRate:int * maxRate:int * interval:TimeSpan * during:TimeSpan
    
    /// <summary>
    /// No virtual users run during the specified duration.
    /// Use this simulation if you need to delay the start of a Scenario or pause it between other load simulations.
    /// For details, see: https://nbomber.com/docs/nbomber/load-simulation
    /// </summary>
    /// <param name="during">The duration of the pause.</param>
    | Pause of during:TimeSpan

/// Thresholds are the pass/fail criteria that you define for your test metrics.
/// The runtime thresholds will be executed periodically to check real-time and final metrics for Scenario and Step.
type Threshold private (stepName: string,
                        checkStep: Expression<Func<StepStats, bool>>,
                        checkScenario: Expression<Func<ScenarioStats, bool>>,
                        checkMetric: Expression<Func<MetricStats, bool>>,
                        abortWhenErrorCount: Nullable<int>,
                        startCheckAfter: Nullable<TimeSpan>) =
    
    /// Gets StepName for the current Scenario's threshold.
    member this.StepName = stepName
    /// Gets Step's check function. This function is executed periodically to monitor and check metrics.
    member this.CheckStep = checkStep
    /// Gets Scenario's check function. This function is executed periodically to monitor and check metrics.
    member this.CheckScenario = checkScenario
    /// Gets Scenario's metric check function. This function is executed periodically to monitor and check metrics.
    member this.CheckMetric = checkMetric
    /// Gets error threshold count. Once this limit is reached, NBomber will terminate the session earlier. The default value is null, meaning NBomber will not end the session early, even if the failed thresholds are met.
    member this.AbortWhenErrorCount = abortWhenErrorCount
    /// Gets the start time (delay) after which NBomber will begin executing the threshold check function.
    member this.StartCheckAfter = startCheckAfter    
    
    /// <summary>
    /// Creates a runtime threshold.
    /// Thresholds are the pass/fail criteria that you define for your test metrics.
    /// </summary>
    /// <param name="checkScenario">Specifies the threshold check function. This function is executed periodically to monitor and check metrics.</param>
    /// <param name="abortWhenErrorCount">Sets the error threshold count. Once this limit is reached, NBomber will terminate the session earlier. The default value is null, meaning NBomber will not end the session early, even if the failed thresholds are met.</param>
    /// <param name="startCheckAfter">Specifies the start time (delay) after which NBomber will begin executing the threshold check function.</param>
    [<CompiledName("Create")>]
    static member create (checkScenario: Expression<Func<ScenarioStats, bool>>,
                          [<Optional;DefaultParameterValue(Nullable<int>())>] abortWhenErrorCount: Nullable<int>,
                          [<Optional;DefaultParameterValue(Nullable<TimeSpan>())>] startCheckAfter: Nullable<TimeSpan>) =
        
        Threshold("", null, checkScenario, null, abortWhenErrorCount, startCheckAfter)

    /// <summary>
    /// Creates a runtime threshold.
    /// Thresholds are the pass/fail criteria that you define for your test metrics.
    /// </summary>
    /// <param name="stepName">Specifies StepName for the current Scenario's threshold.</param>
    /// <param name="checkStep">Specifies the threshold check function. This function is executed periodically to monitor and check metrics.</param>
    /// <param name="abortWhenErrorCount">Sets the error threshold count. Once this limit is reached, NBomber will terminate the session earlier. The default value is null, meaning NBomber will not end the session early, even if the failed thresholds are met.</param>
    /// <param name="startCheckAfter">Specifies the start time (delay) after which NBomber will begin executing the threshold check function.</param>
    [<CompiledName("Create")>]         
    static member create (stepName: string,
                          checkStep: Expression<Func<StepStats, bool>>,
                          [<Optional;DefaultParameterValue(Nullable<int>())>] abortWhenErrorCount: Nullable<int>,
                          [<Optional;DefaultParameterValue(Nullable<TimeSpan>())>] startCheckAfter: Nullable<TimeSpan>) =
        
        Threshold(stepName, checkStep, null, null, abortWhenErrorCount, startCheckAfter)
        
    /// <summary>
    /// Creates a runtime threshold.
    /// Thresholds are the pass/fail criteria that you define for your test metrics.
    /// </summary>    
    /// <param name="checkMetric">Specifies the threshold check function for the current Scenario's metrics. This function is executed periodically to monitor and check metrics.</param>
    /// <param name="abortWhenErrorCount">Sets the error threshold count. Once this limit is reached, NBomber will terminate the session earlier. The default value is null, meaning NBomber will not end the session early, even if the failed thresholds are met.</param>
    /// <param name="startCheckAfter">Specifies the start time (delay) after which NBomber will begin executing the threshold check function.</param>
    [<CompiledName("Create")>]         
    static member create (checkMetric: Expression<Func<MetricStats, bool>>,
                          [<Optional;DefaultParameterValue(Nullable<int>())>] abortWhenErrorCount: Nullable<int>,
                          [<Optional;DefaultParameterValue(Nullable<TimeSpan>())>] startCheckAfter: Nullable<TimeSpan>) =
        
        Threshold("", null, null, checkMetric, abortWhenErrorCount, startCheckAfter)         
        
type ScenarioProps = {
    ScenarioName: string
    Init: (IScenarioInitContext -> Task) option
    Clean: (IScenarioInitContext -> Task) option    
    Run: (IScenarioContext -> Task<IResponse>) option
    WarmUpDuration: TimeSpan option
    LoadSimulations: LoadSimulation list
    /// <summary>
    /// Gets load simulations that will be executed during the warm-up phase.
    /// When it's empty, the warm-up phase reuses LoadSimulations capped by WarmUpDuration.
    /// When it's not empty, the warm-up phase runs these simulations to their full planned duration and WarmUpDuration is ignored.
    /// <see href="https://nbomber.com/docs/nbomber/scenario#scenario-warmup">Documentation link</see>
    /// </summary>
    WarmUpSimulations: LoadSimulation list
    Thresholds: Threshold list
    RestartIterationOnFail: bool
    MaxFailCount: int
    Weight: int option
    StatsBasedOnIterations: bool
    Tags: IReadOnlyDictionary<string,string>
}

/// Provides details about the Scenario that is scheduled to start.
type ScenarioStartInfo = {
    /// Gets Scenario name.
    ScenarioName: string
    /// Scenario tags (e.g., env=prod, team=payments).
    Tags: IReadOnlyDictionary<string,string>
    /// Gets Scenario's sorting index. It can be used to order Scenario on UI. 
    SortIndex: int
}

/// Provides session details about the Scenarios that are scheduled to start.
type SessionStartInfo = {
    /// Gets list of Scenarios that are scheduled to start
    Scenarios: ScenarioStartInfo[]
}

/// ReportingSink provides functionality for saving real-time and final statistics.
type IReportingSink =
    inherit IDisposable
    /// Gets the name of the reporting sink.    
    abstract SinkName: string
    
    /// <summary>
    /// Initializes the reporting sink.
    /// This method is called before the test starts, and is typically used to read configuration settings and establishes a connection to reporting data storage.
    /// </summary>
    /// <param name="context">Provides access to NBomber's base execution context, including logger, node info, and test metadata.</param>
    /// <param name="infraConfig">Represents the infrastructure-specific JSON configuration.</param>
    abstract Init: context:IBaseContext * infraConfig:IConfiguration -> Task
    
    /// <summary>
    /// Signals that the test session has started.
    /// You can use it as a marker that the session with the scenarios has just started.
    /// This method is called after the warm-up and right before the bombing begins,
    /// so it is the last place to prepare for real-time data.
    /// </summary>
    /// <param name="sessionInfo">Contains metadata about the test session and scenarios that will be executed.</param>   
    abstract Start: sessionInfo:SessionStartInfo -> Task
    
    /// <summary>
    /// Saves real-time performance statistics during the test run.
    /// This method is invoked periodically based on the configured <c>ReportingInterval</c> to capture intermediate metrics.
    /// </summary>
    /// <param name="stats">Real-time stats data of the running scenarios.</param>
    abstract SaveRealtimeStats: stats:ScenarioStats[] -> Task
    
    /// <summary>
    /// Saves custom metrics collected during scenario execution.
    /// This method is invoked periodically based on the configured <c>ReportingInterval</c>,
    /// allowing the reporting sink to persist user-defined metrics such as counters, gauges, or other performance indicators.
    /// </summary>
    /// <param name="metrics">A collection of metrics captured during the test session.</param>
    /// <returns>A task that represents the asynchronous operation of saving the metrics.</returns>
    abstract SaveRealtimeMetrics: metrics:MetricStats -> Task

    /// <summary>
    /// Saves the results of runtime threshold checks during the test run.
    /// This method is invoked periodically based on the configured <c>ReportingInterval</c>.    
    /// </summary>
    /// <param name="thresholds">Thresholds that failed in the current interval.</param>
    /// <returns>A task that represents the asynchronous operation of saving the thresholds.</returns>
    abstract SaveRealtimeThresholds: thresholds:ThresholdStats[] -> Task

    /// <summary>
    /// Saves final aggregated statistics after the test has completed.
    /// This method is called once at the end of the test session to persist final results.
    /// It is called after <see cref="M:NBomber.Contracts.IReportingSink.Stop"/>,
    /// so the sink must still be able to write data at this point.
    /// </summary>
    /// <param name="stats">The complete set of final statistics for all executed scenarios.</param>
    abstract SaveFinalStats: stats:NodeStats -> Task

    /// <summary>
    /// Signals that the test session has ended
    /// and no more real-time data will be sent.
    /// This method is called before <see cref="M:NBomber.Contracts.IReportingSink.SaveFinalStats(NBomber.Contracts.Stats.NodeStats)"/>,
    /// so it should not close connections or release resources that are needed to save the final stats.
    /// Use it to flush buffered real-time data or to stop background work.
    /// Release resources (e.g., network or database connections) in <c>Dispose</c>.
    /// </summary>
    abstract Stop: unit -> Task

/// WorkerPlugin provides functionality for building background workers.
/// The basic concept of a background worker - it's a worker that starts in parallel with a test and does some work, and then can return statistics that will be included into report.
/// A good example of a background worker is PingPlugin which checks the physical latency between NBomber's agent and target system and then prints results in a report. 
type IWorkerPlugin =
    inherit IDisposable
    abstract PluginName: string
    
    /// <summary>
    /// Inits WorkerPlugin.
    /// Usually, in this method, WorkerPlugin reads JSON configuration and prepare all necessary dependencies.
    /// </summary>
    /// <param name="context">Base NBomber execution context. It can be used to get a logger, test info, etc.</param>    
    /// <param name="infraConfig">Represent JSON config for infrastructure.</param>
    abstract Init: context:IBaseContext * infraConfig:IConfiguration -> Task
    
    /// <summary>
    /// Starts execution, signifying the START event of the load test session.
    /// </summary>
    /// <param name="sessionInfo">Provides session details about the Scenarios that are scheduled to start</param>
    abstract Start: sessionInfo:SessionStartInfo -> Task
        
    /// <summary>
    /// Gets plugin data.
    /// </summary>
    /// <param name="stats">Final stats data of the finished scenarios.</param>
    abstract GetData: stats:NodeStats -> Task<PluginData>
    
    /// <summary>
    /// Stops execution.    
    /// This method can also be used to clean up resources, such as database connections.     
    /// </summary>
    abstract Stop: unit -> Task

/// Provides methods for creating custom metric instances, such as counters and gauges,
/// which can be used to track custom performance or business metrics during a test run.
type Metric =
    
    /// <summary>
    /// Creates a new counter metric.
    /// A counter is used to track cumulative values, such as the number of successful requests or errors over time.
    /// </summary>
    /// <param name="metricName">The name of the counter metric.</param>
    /// <param name="unitOfMeasure">The unit of measure associated with the counter (e.g., "req", "errors").</param>
    /// <returns>An instance of <see cref="ICounter"/> that can be incremented during scenario execution.</returns>
    [<CompiledName("CreateCounter")>]
    static member createCounter(metricName, unitOfMeasure) =
        Counter(metricName, unitOfMeasure) :> ICounter
        
    /// <summary>
    /// Creates a new gauge metric.
    /// A gauge is used to track a current value that can go up or down, such as CPU usage, response time, or active users.
    /// </summary>
    /// <param name="metricName">The name of the gauge metric.</param>
    /// <param name="unitOfMeasure">The unit of measure associated with the gauge (e.g., "ms", "users").</param>
    /// <returns>An instance of <see cref="IGauge"/> that can be updated with values during scenario execution.</returns>            
    [<CompiledName("CreateGauge")>]        
    static member createGauge(metricName, unitOfMeasure) =
        Gauge(metricName, unitOfMeasure) :> IGauge

type ApplicationType =
    | Process = 0
    | Console = 1

/// Provides extension methods for searching and retrieving statistics data
type StatsExtensions() =    
    
    static let rec findStatus (stats: StatusCodeStats[]) (code: string) (index: int) =
        if index >= stats.Length then
            ValueNone
        elif stats[index].StatusCode = code then
            ValueSome stats[index]        
        else
            findStatus stats code (index + 1)
            
    static let rec findScenario (stats: ScenarioStats[]) (name: string) (index: int) =
        if index >= stats.Length then
            ValueNone
        elif stats[index].ScenarioName = name then
            ValueSome stats[index]        
        else
            findScenario stats name (index + 1)
            
    static let rec findStep (stats: StepStats[]) (name: string) (index: int) =
        if index >= stats.Length then
            ValueNone
        elif stats[index].StepName = name then
            ValueSome stats[index]        
        else
            findStep stats name (index + 1)            
    
    static let rec findCounterMetric (counters: CounterStats[]) (metricName: string) (index: int) =
        if index >= counters.Length then
            ValueNone
        elif counters[index].MetricName = metricName then
            ValueSome counters[index]        
        else
            findCounterMetric counters metricName (index + 1)
    
    static let rec findGaugeMetric (gauges: GaugeStats[]) (metricName: string) (index: int) =
        if index >= gauges.Length then
            ValueNone
        elif gauges[index].MetricName = metricName then
            ValueSome gauges[index]        
        else
            findGaugeMetric gauges metricName (index + 1)
    
    /// Retrieves the `StatusCodeStats` with the specified status code.
    /// Throws a `KeyNotFoundException` if the status code is not found.
    [<Extension>]
    static member Get(statusCodes: StatusCodeStats[], statusCode: string) =
        match findStatus statusCodes statusCode 0 with
        | ValueSome v -> v
        | ValueNone   -> raise (KeyNotFoundException $"Status code: '{statusCode}' is not found.") 
        
    /// Finds the `StatusCodeStats` with the specified status code.
    /// Returns the matched `StatusCodeStats` if found, otherwise `null`.        
    [<Extension>]
    static member Find(statusCodes: StatusCodeStats[], statusCode: string) =
        findStatus statusCodes statusCode 0
        |> ValueOption.defaultValue(Unchecked.defaultof<_>)        

    /// Checks if a `StatusCodeStats` with the specified status code exists.
    /// Returns `true` if found, otherwise `false`.
    [<Extension>]
    static member Exists(statusCodes: StatusCodeStats[], statusCode: string) =
        findStatus statusCodes statusCode 0
        |> ValueOption.isSome
            
    /// Retrieves the `ScenarioStats` with the specified scenario name.
    /// Throws a `KeyNotFoundException` if the scenario name is not found.            
    [<Extension>]
    static member Get(scenarioStats: ScenarioStats[], name: string) =
        match findScenario scenarioStats name 0 with        
        | ValueSome v -> v
        | ValueNone   -> raise (KeyNotFoundException $"Scenario: '{name}' is not found.")                
          
    /// Finds the `ScenarioStats` with the specified scenario name.
    /// Returns the matched `ScenarioStats` if found, otherwise `null`.            
    [<Extension>]
    static member Find(scenarioStats: ScenarioStats[], name: string) =
        findScenario scenarioStats name 0
        |> ValueOption.defaultValue(Unchecked.defaultof<_>)
        
    /// Checks if a `ScenarioStats` with the specified scenario name exists.
    /// Returns `true` if found, otherwise `false`.        
    [<Extension>]
    static member Exists(scenarioStats: ScenarioStats[], name: string) =
        findScenario scenarioStats name 0
        |> ValueOption.isSome
        
    /// Retrieves the `StepStats` with the specified step name.
    /// Throws a `KeyNotFoundException` if the step name is not found.        
    [<Extension>]
    static member Get(stepStats: StepStats[], name: string) =        
        match findStep stepStats name 0 with        
        | ValueSome v -> v
        | ValueNone   -> raise (KeyNotFoundException $"Step: '{name}' is not found.")         

    /// Finds the `StepStats` with the specified step name.
    /// Returns the matched `StepStats` if found, otherwise `null`.            
    [<Extension>]
    static member Find(stepStats: StepStats[], name: string) =
        findStep stepStats name 0
        |> ValueOption.defaultValue(Unchecked.defaultof<_>)        
        
    /// Checks if a `StepStats` with the specified step name exists.
    /// Returns `true` if found, otherwise `false`.
    [<Extension>]
    static member Exists(stepStats: StepStats[], name: string) =
        findStep stepStats name 0
        |> ValueOption.isSome
        
    /// Finds the `CounterStats` with the specified metric name.
    /// Returns the matched `CounterStats` if found, otherwise `null`.        
    [<Extension>]
    static member Find(counters: CounterStats[], metricName: string) =
        findCounterMetric counters metricName 0
        |> ValueOption.defaultValue(Unchecked.defaultof<_>)
        
    /// Retrieves the `CounterStats` with the specified metric name.
    /// Throws a `KeyNotFoundException` if the metric name is not found.        
    [<Extension>]
    static member Get(counters: CounterStats[], metricName: string) =        
        match findCounterMetric counters metricName 0 with        
        | ValueSome v -> v
        | ValueNone   -> raise (KeyNotFoundException $"Counter metric: '{metricName}' is not found.")
        
    /// Checks if a `CounterStats` with the specified metric name exists.
    /// Returns `true` if found, otherwise `false`.        
    [<Extension>]
    static member Exists(counters: CounterStats[], metricName: string) =
        findCounterMetric counters metricName 0
        |> ValueOption.isSome
        
    /// Finds the `GaugeStats` with the specified metric name.
    /// Returns the matched `GaugeStats` if found, otherwise `null`.          
    [<Extension>]
    static member Find(gauges: GaugeStats[], metricName: string) =
        findGaugeMetric gauges metricName 0
        |> ValueOption.defaultValue(Unchecked.defaultof<_>)
        
    /// Retrieves the `GaugeStats` with the specified metric name.
    /// Throws a `KeyNotFoundException` if the metric name is not found.        
    [<Extension>]
    static member Get(gauges: GaugeStats[], metricName: string) =        
        match findGaugeMetric gauges metricName 0 with        
        | ValueSome v -> v
        | ValueNone   -> raise (KeyNotFoundException $"Gauge metric: '{metricName}' is not found.")
        
    /// Checks if a `GaugeStats` with the specified metric name exists.
    /// Returns `true` if found, otherwise `false`.         
    [<Extension>]
    static member Exists(gauges: GaugeStats[], metricName: string) =
        findGaugeMetric gauges metricName 0
        |> ValueOption.isSome                                            