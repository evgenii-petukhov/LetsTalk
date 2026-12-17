import {
    afterEach,
    beforeEach,
    describe,
    expect,
    it,
    vi,
    type MockedObject,
} from 'vitest';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ReactiveFormsModule, FormBuilder } from '@angular/forms';
import { Router } from '@angular/router';
import { LoginByEmailComponent } from './login-by-email.component';
import { ApiService } from '../../../services/api.service';
import { ErrorService } from '../../../services/error.service';
import { errorMessages } from '../../../constants/errors';
import { SessionService } from '../../../services/session.service';
import { InlineCountdownStubComponent } from '../inline-countdown/inline-countdown.component.stub';
import {
    GenerateLoginCodeResponseDto,
    LoginResponseDto,
} from '../../../api-client/api-client';

describe('LoginByEmailComponent', () => {
    let component: LoginByEmailComponent;
    let fixture: ComponentFixture<LoginByEmailComponent>;
    let apiService: MockedObject<ApiService>;
    let sessionService: MockedObject<SessionService>;
    let errorService: MockedObject<ErrorService>;
    let router: MockedObject<Router>;

    beforeEach(async () => {
        apiService = {
            loginByEmail: vi.fn().mockName('ApiService.loginByEmail'),
            generateLoginCode: vi.fn().mockName('ApiService.generateLoginCode'),
        } as MockedObject<ApiService>;
        apiService.loginByEmail.mockResolvedValue(
            new LoginResponseDto({ success: true }),
        );
        apiService.generateLoginCode.mockResolvedValue(
            new GenerateLoginCodeResponseDto({ codeValidInSeconds: 60 }),
        );
        sessionService = {
            refresh: vi.fn().mockName('SessionService.refresh'),
        } as unknown as MockedObject<SessionService>;
        sessionService.refresh.mockResolvedValue(true);
        errorService = {
            handleError: vi.fn().mockName('ErrorService.handleError'),
        } as MockedObject<ErrorService>;
        router = {
            navigate: vi.fn().mockName('Router.navigate'),
        } as MockedObject<Router>;

        await TestBed.configureTestingModule({
            declarations: [LoginByEmailComponent, InlineCountdownStubComponent],
            imports: [ReactiveFormsModule],
            providers: [
                FormBuilder,
                { provide: Router, useValue: router },
                { provide: ApiService, useValue: apiService },
                { provide: SessionService, useValue: sessionService },
                { provide: ErrorService, useValue: errorService },
            ],
        }).compileComponents();

        fixture = TestBed.createComponent(LoginByEmailComponent);
        component = fixture.componentInstance;
    });

    it('should create the component', () => {
        expect(component).toBeTruthy();
    });

    it('should have a form with email and code controls', () => {
        // Arrange

        // Act

        // Assert
        expect(component.form.contains('email')).toBe(true);
        expect(component.form.contains('code')).toBe(true);
    });

    it('should make the email control required and validate email format', () => {
        // Arrange
        const emailControl = component.form.get('email');

        // Act
        emailControl.setValue('');

        // Assert
        expect(emailControl.valid).toBe(false);

        // Act
        emailControl.setValue('test@example.com');

        // Assert
        expect(emailControl.valid).toBe(true);
    });

    it('should make the code control required and validate code format', () => {
        // Arrange
        const codeControl = component.form.get('code');

        // Act
        codeControl.setValue('');

        // Assert
        expect(codeControl.valid).toBe(false);

        // Act
        codeControl.setValue('1234');

        // Assert
        expect(codeControl.valid).toBe(true);
    });

    it('should call onSubmit and handle code request correctly', async () => {
        // Arrange
        component.form.setValue({ email: 'test@example.com', code: '' });

        // Act
        await component.onSubmit();

        // Assert
        expect(apiService.generateLoginCode).toHaveBeenCalledWith(
            'test@example.com',
        );
        expect(component.isCodeRequested()).toBe(true);
        expect(component.isCodeRequestInProgress()).toBe(false);
        expect(component.codeValidInSeconds()).toBe(60);
    });

    it('should handle code request error correctly', async () => {
        // Arrange
        apiService.generateLoginCode.mockRejectedValue(new Error('error'));
        component.form.setValue({ email: 'test@example.com', code: '' });

        // Act
        await component.onSubmit();

        // Assert
        expect(errorService.handleError).toHaveBeenCalled();
        expect(component.isCodeRequestInProgress()).toBe(false);
    });

    it('should call submit and handle login response correctly', async () => {
        // Arrange
        component.form.setValue({ email: 'test@example.com', code: '1234' });
        router.navigate.mockResolvedValue(true);

        // Act
        await component.onSubmit();

        // Assert
        expect(apiService.loginByEmail).toHaveBeenCalledWith(
            'test@example.com',
            1234,
        );
        expect(sessionService.refresh).toHaveBeenCalled();
        expect(router.navigate).toHaveBeenCalledWith(['chats']);
        expect(component.isSubmitInProgress()).toBe(false);
    });

    it('should show a message and stay on the page when the browser did not keep the session', async () => {
        // Arrange
        component.form.setValue({ email: 'test@example.com', code: '1234' });
        sessionService.refresh.mockResolvedValue(false);

        // Act
        await component.onSubmit();

        // Assert
        expect(errorService.handleError).toHaveBeenCalledWith(
            undefined,
            errorMessages.sessionNotKept,
        );
        expect(router.navigate).not.toHaveBeenCalled();
        expect(component.isSubmitInProgress()).toBe(false);
    });

    it('should handle submit error correctly', async () => {
        // Arrange
        apiService.loginByEmail.mockRejectedValue(new Error('error'));
        component.form.setValue({ email: 'test@example.com', code: '1234' });

        // Act
        await component.onSubmit();

        // Assert
        expect(errorService.handleError).toHaveBeenCalled();
        expect(component.isSubmitInProgress()).toBe(false);
    });

    it('should navigate to chats on back button click', async () => {
        // Arrange
        router.navigate.mockResolvedValue(true);

        // Act
        await component.onBack();

        // Assert
        expect(router.navigate).toHaveBeenCalledWith(['chats']);
    });

    it('should set isCodeRequested to false when timer expires', () => {
        // Arrange

        // Act
        component.onTimerExpired();

        // Assert
        expect(component.isCodeRequested()).toBe(false);
    });

    it('should clear the code when the timer expires', () => {
        // Arrange
        component.form.setValue({ email: 'test@example.com', code: '1234' });

        // Act
        component.onTimerExpired();

        // Assert
        expect(component.form.controls.code.value).toBeFalsy();
    });

    it('should request a new code, not resubmit the rejected one, after the timer expires', async () => {
        // Arrange
        const email = 'test@example.com';
        component.form.setValue({ email, code: '' });
        await component.onSubmit();
        component.form.setValue({ email, code: '1234' });
        apiService.loginByEmail.mockRejectedValue(new Error('Code has expired'));
        await component.onSubmit();
        apiService.loginByEmail.mockClear();
        apiService.generateLoginCode.mockClear();
        component.onTimerExpired();

        // Act
        await component.onSubmit();

        // Assert
        expect(apiService.generateLoginCode).toHaveBeenCalledWith(email);
        expect(apiService.loginByEmail).not.toHaveBeenCalled();
    });

    it('should display the countdown timer if code is requested and valid in seconds is greater than 0', () => {
        // Arrange

        // Act
        component.isCodeRequested.set(true);
        component.codeValidInSeconds.set(60);
        fixture.detectChanges();

        // Assert
        const countdownElement = fixture.nativeElement.querySelector(
            'app-inline-countdown',
        );
        expect(countdownElement).toBeTruthy();
    });

    it('should call onSubmit when the code is valid and form is valid', () => {
        // Arrange
        vi.spyOn(component, 'onSubmit');
        component.form.get('email').setValue('test@example.com');
        component.form.get('code').setValue('1234');

        // Act
        component.onCodeChange();

        // Assert
        expect(component.onSubmit).toHaveBeenCalled();
    });

    it('should call onSubmit when valid code is entered and form is valid (input event raised)', () => {
        // Arrange
        vi.spyOn(component, 'onSubmit');
        component.isCodeRequested.set(true);
        component.form.get('email').setValue('test@example.com');
        fixture.detectChanges();

        const codeInput = fixture.nativeElement.querySelector('#code');

        // Act
        codeInput.value = '1234';
        codeInput.dispatchEvent(new Event('input'));

        // Assert
        expect(component.onSubmit).toHaveBeenCalled();
    });

    describe('code control during submit', () => {
        const email = 'test@example.com';

        it('should disable the code control while pending and enable it after resolve', async () => {
            // Arrange
            component.form.setValue({ email, code: '1234' });
            let resolveLogin: (v: LoginResponseDto) => void;
            apiService.loginByEmail.mockReturnValue(
                new Promise((resolve) => (resolveLogin = resolve)),
            );

            // Act
            const submitPromise = component.onSubmit();

            // Assert
            expect(apiService.loginByEmail).toHaveBeenCalledWith(email, 1234);
            expect(component.form.controls.code.disabled).toBe(true);

            resolveLogin(new LoginResponseDto({ success: true }));
            await submitPromise;
            expect(component.form.controls.code.enabled).toBe(true);
        });

        it('should enable the code control again after reject', async () => {
            // Arrange
            component.form.setValue({ email, code: '1234' });
            let rejectLogin: (e: Error) => void;
            apiService.loginByEmail.mockReturnValue(
                new Promise((_, reject) => (rejectLogin = reject)),
            );

            // Act
            const submitPromise = component.onSubmit();

            // Assert
            expect(component.form.controls.code.disabled).toBe(true);

            rejectLogin(new Error('error'));
            await submitPromise;
            expect(component.form.controls.code.enabled).toBe(true);
        });
    });

    describe('cancelling during a pending submit', () => {
        const email = 'test@example.com';

        it('should not check the session or navigate to chats when the request resolves later', async () => {
            // Arrange
            component.form.setValue({ email, code: '1234' });
            router.navigate.mockResolvedValue(true);
            let resolveLogin: (v: LoginResponseDto) => void;
            apiService.loginByEmail.mockReturnValue(
                new Promise((resolve) => (resolveLogin = resolve)),
            );
            const submitPromise = component.onSubmit();
            await component.onBack();
            router.navigate.mockClear();

            // Act
            resolveLogin(new LoginResponseDto({ success: true }));
            await submitPromise;

            // Assert
            expect(sessionService.refresh).not.toHaveBeenCalled();
            expect(router.navigate).not.toHaveBeenCalled();
        });

        it('should not show an error when the request rejects after cancelling', async () => {
            // Arrange
            component.form.setValue({ email, code: '1234' });
            router.navigate.mockResolvedValue(true);
            let rejectLogin: (e: Error) => void;
            apiService.loginByEmail.mockReturnValue(
                new Promise((_, reject) => (rejectLogin = reject)),
            );
            const submitPromise = component.onSubmit();
            await component.onBack();

            // Act
            rejectLogin(new Error('error'));
            await submitPromise;

            // Assert
            expect(errorService.handleError).not.toHaveBeenCalled();
        });
    });

    describe('countdown during submit', () => {
        const email = 'test@example.com';

        afterEach(() => {
            vi.useRealTimers();
        });

        const query = (selector: string) =>
            fixture.nativeElement.querySelector(selector);

        it('should hide the countdown and show a placeholder while the code is being submitted', async () => {
            // Arrange
            component.isCodeRequested.set(true);
            component.codeValidInSeconds.set(60);
            component.form.setValue({ email, code: '1234' });
            let resolveLogin: (v: LoginResponseDto) => void;
            apiService.loginByEmail.mockReturnValue(
                new Promise((resolve) => (resolveLogin = resolve)),
            );

            // Act
            const submitPromise = component.onSubmit();
            fixture.detectChanges();

            // Assert
            expect(query('app-inline-countdown')).toBeNull();
            expect(fixture.nativeElement.textContent).toContain(
                'Checking the code...',
            );

            resolveLogin(new LoginResponseDto({ success: true }));
            await submitPromise;
        });

        it('should keep the countdown visible while the code is being requested', async () => {
            // Arrange
            component.form.setValue({ email, code: '' });
            component.isCodeRequested.set(true);
            component.codeValidInSeconds.set(60);
            let resolveCode: (v: GenerateLoginCodeResponseDto) => void;
            apiService.generateLoginCode.mockReturnValue(
                new Promise((resolve) => (resolveCode = resolve)),
            );

            // Act
            const requestPromise = component.onSubmit();
            fixture.detectChanges();

            // Assert
            expect(component.isCodeRequestInProgress()).toBe(true);
            expect(query('app-inline-countdown')).toBeTruthy();

            resolveCode(
                new GenerateLoginCodeResponseDto({ codeValidInSeconds: 60 }),
            );
            await requestPromise;
        });

        it('should resume the countdown from the remaining time after a failed submit', async () => {
            // Arrange
            vi.useFakeTimers();
            component.form.setValue({ email, code: '' });
            await component.onSubmit();
            component.form.setValue({ email, code: '1234' });
            apiService.loginByEmail.mockRejectedValue(new Error('error'));
            vi.advanceTimersByTime(20_000);

            // Act
            await component.onSubmit();

            // Assert
            expect(component.codeValidInSeconds()).toBe(40);
            expect(component.isCountDownShown()).toBe(true);
        });

        it('should mark the code as expired after a failed submit past the validity window', async () => {
            // Arrange
            vi.useFakeTimers();
            component.form.setValue({ email, code: '' });
            await component.onSubmit();
            component.form.setValue({ email, code: '1234' });
            apiService.loginByEmail.mockRejectedValue(new Error('error'));
            vi.advanceTimersByTime(61_000);

            // Act
            await component.onSubmit();

            // Assert
            expect(component.isCodeRequested()).toBe(false);
        });
    });
});
