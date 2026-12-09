import { useEffect, useState } from "react";
import { Link as RouterLink, Navigate, useLocation, useNavigate } from "react-router-dom";
import {
  Alert,
  AlertIcon,
  Box,
  Button,
  Checkbox,
  CheckboxGroup,
  Flex,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  Grid,
  Heading,
  HStack,
  Icon,
  Input,
  InputGroup,
  InputLeftAddon,
  InputRightAddon,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  Textarea,
  useToast,
} from "@chakra-ui/react";
import { FaArrowLeft, FaEnvelope, FaInstagram, FaPhone, FaTelegramPlane, FaUser } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import ImagePicker from "../admin/ImagePicker";
import i18n from "../../i18n";
import { countryName } from "../../i18n/names";
import { COUNTRIES } from "../../constants/countries";
import { HOTEL_SERVICE_TYPES, serviceInfo } from "../../constants/hotelServices";
import { fetchApartment, saveApartment } from "../../services/apartments";
import { getCurrentUser, getCurrentUserId, isAuthorized } from "../../services/auth";

const EMPTY = {
  title: "",
  description: "",
  price: "",
  country: "",
  state: "",
  city: "",
  street: "",
  postalCode: "",
  telegram: "",
  instagram: "",
  amenities: [],
};

const HANDLE_RE = /^@[A-Za-z0-9_.]{2,}$/;

// Same limits as Create/UpdateApartmentCommandValidator + AddressValidator on the backend.
const validate = (v, isEdit, fileCount, t) => {
  const max = (n) => t("forms.maxChars", { count: n });
  return {
    title: (v.title.trim().length < 3 && t("forms.minChars", { count: 3 })) || (v.title.length > 100 && max(100)),
    description: (!v.description.trim() && t("apartments.form.errors.description")) || (v.description.length > 500 && max(500)),
    price: !(Number(v.price) > 0) && t("forms.pricePositive"),
    country: !v.country && t("forms.chooseCountry"),
    state: (!v.state.trim() && t("forms.enterState")) || (v.state.length > 100 && max(100)),
    city: (!v.city.trim() && t("forms.enterCity")) || (v.city.length > 100 && max(100)),
    street: (!v.street.trim() && t("forms.enterStreet")) || (v.street.length > 200 && max(200)),
    postalCode: (!v.postalCode.trim() && t("forms.enterPostalCode")) || (v.postalCode.length > 20 && max(20)),
    telegram: v.telegram && !HANDLE_RE.test(v.telegram) && t("apartments.form.errors.handle"),
    instagram: v.instagram && !HANDLE_RE.test(v.instagram) && t("apartments.form.errors.handleNotLink"),
    images: !isEdit && fileCount === 0 && t("forms.addPhoto"),
  };
};

function Section({ title, description, children }) {
  return (
    <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 5, md: 7 }}>
      <Heading size="md">{title}</Heading>
      {description && (
        <Text color="gray.500" fontSize="sm" mt={1}>
          {description}
        </Text>
      )}
      <Box mt={5}>{children}</Box>
    </Box>
  );
}

/** Create (no apartmentId) or edit an apartment. Only the owner can edit. */
function ApartmentForm({ apartmentId }) {
  const { t } = useTranslation();
  const isEdit = Boolean(apartmentId);
  const navigate = useNavigate();
  const location = useLocation();
  const toast = useToast();
  const user = getCurrentUser();

  const [values, setValues] = useState(EMPTY);
  const [existingImages, setExistingImages] = useState([]);
  const [files, setFiles] = useState([]);
  const [touched, setTouched] = useState({});
  const [loading, setLoading] = useState(isEdit);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!isEdit || !isAuthorized()) return;
    fetchApartment(apartmentId).then((data) => {
      if (!data) {
        setError(i18n.t("apartments.form.notExists"));
        setLoading(false);
        return;
      }
      if (data.ownerId !== getCurrentUserId()) {
        navigate(`/apartments/${apartmentId}`, { replace: true });
        return;
      }
      let a = {};
      try {
        a = JSON.parse(data.jsonAddress || "{}");
      } catch {
        a = {};
      }
      setValues({
        title: data.title ?? "",
        description: data.description ?? "",
        price: String(data.price ?? ""),
        country: a.Country ?? "",
        state: a.State ?? "",
        city: a.City ?? "",
        street: a.Street ?? "",
        postalCode: a.PostalCode ?? "",
        telegram: data.telegram ?? "",
        instagram: data.instagram ?? "",
        amenities: data.amenities ?? [],
      });
      setExistingImages((data.images ?? []).filter(Boolean));
      // Saved values that break today's rules (e.g. an Instagram link) are shown right away.
      setTouched({ telegram: true, instagram: true });
      setLoading(false);
    });
  }, [isEdit, apartmentId, navigate]);

  if (!isAuthorized()) return <Navigate to="/login" replace state={{ from: location.pathname }} />;

  const errors = validate(values, isEdit, files.length, t);
  const hasErrors = Object.values(errors).some(Boolean);
  const invalid = (name) => Boolean(touched[name] && errors[name]);
  const field = (name) => ({
    value: values[name],
    onChange: (e) => setValues((v) => ({ ...v, [name]: e.target.value })),
    onBlur: () => setTouched((prev) => ({ ...prev, [name]: true })),
  });
  const countries = values.country && !COUNTRIES.includes(values.country) ? [values.country, ...COUNTRIES] : COUNTRIES;

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (hasErrors) {
      setTouched(Object.fromEntries(Object.keys(errors).map((k) => [k, true])));
      setError(t("forms.needAttention"));
      return;
    }

    // CreateApartmentForm uses PriceForNight, UpdateApartmentForm uses Price.
    const data = new FormData();
    data.append("Title", values.title.trim());
    data.append("Description", values.description.trim());
    data.append(isEdit ? "Price" : "PriceForNight", values.price);
    data.append("Country", values.country);
    data.append("State", values.state.trim());
    data.append("City", values.city.trim());
    data.append("Street", values.street.trim());
    data.append("PostalCode", values.postalCode.trim());
    if (values.telegram) data.append("Telegram", values.telegram.trim());
    if (values.instagram) data.append("Instagram", values.instagram.trim());
    // The full list every time: the backend replaces the saved one, so unticking works too.
    values.amenities.forEach((a) => data.append("Amenities", a));
    files.forEach((f) => data.append("Images", f));

    setSaving(true);
    setError("");
    const result = await saveApartment(apartmentId, data);
    setSaving(false);

    if (!result.ok) {
      setError(result.message);
      return;
    }
    toast({ title: isEdit ? t("apartments.form.updated") : t("apartments.form.listed"), status: "success", duration: 3000 });
    navigate(isEdit ? `/apartments/${apartmentId}` : "/profile?tab=apartments");
  };

  if (loading) {
    return (
      <Box maxW="5xl" mx="auto" px={{ base: 4, md: 8 }} py={10}>
        <Skeleton h="40px" w="300px" mb={6} />
        <Skeleton h="400px" borderRadius="card" />
      </Box>
    );
  }

  return (
    <Box maxW="5xl" mx="auto" px={{ base: 4, md: 8 }} py={{ base: 6, md: 10 }}>
      <Button
        as={RouterLink}
        to={isEdit ? `/apartments/${apartmentId}` : "/apartments"}
        variant="ghost"
        size="sm"
        leftIcon={<FaArrowLeft />}
        ml={-3}
        mb={3}
      >
        {isEdit ? t("apartments.backToApartment") : t("apartments.all")}
      </Button>
      <Heading size="xl">{isEdit ? t("apartments.form.editTitle") : t("footer.listYourApartment")}</Heading>
      <Text color="gray.500" mt={1} mb={8}>
        {isEdit ? t("apartments.form.editSubtitle") : t("apartments.form.createSubtitle")}
      </Text>

      <Grid
        as="form"
        onSubmit={handleSubmit}
        noValidate
        templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 2fr) minmax(0, 1fr)" }}
        gap={8}
        alignItems="start"
      >
        <Stack spacing={6} minW={0}>
          <Section title={t("apartments.form.basics")} description={t("apartments.form.basicsHint")}>
            <Stack spacing={5}>
              <FormControl isRequired isInvalid={invalid("title")}>
                <FormLabel fontSize="sm">{t("apartments.form.title")}</FormLabel>
                <Input {...field("title")} maxLength={100} placeholder={t("apartments.form.titlePlaceholder")} autoFocus={!isEdit} />
                <FormErrorMessage>{errors.title}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("description")}>
                <FormLabel fontSize="sm">{t("forms.description")}</FormLabel>
                <Textarea {...field("description")} rows={5} maxLength={500} placeholder={t("apartments.form.descriptionPlaceholder")} />
                <FormHelperText textAlign="right">{values.description.length} / 500</FormHelperText>
                <FormErrorMessage>{errors.description}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("price")} maxW={{ sm: "260px" }}>
                <FormLabel fontSize="sm">{t("forms.pricePerNight")}</FormLabel>
                <InputGroup>
                  <InputLeftAddon>$</InputLeftAddon>
                  <Input {...field("price")} type="number" min={1} step="0.01" />
                  <InputRightAddon>{t("listing.perNight")}</InputRightAddon>
                </InputGroup>
                <FormErrorMessage>{errors.price}</FormErrorMessage>
              </FormControl>
            </Stack>
          </Section>

          <Section title={t("forms.address")} description={t("apartments.form.addressHint")}>
            <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
              <FormControl isRequired isInvalid={invalid("country")}>
                <FormLabel fontSize="sm">{t("listing.country")}</FormLabel>
                <Select {...field("country")} placeholder={t("forms.chooseCountry")}>
                  {countries.map((c) => (
                    <option key={c} value={c}>
                      {countryName(c)}
                    </option>
                  ))}
                </Select>
                <FormErrorMessage>{errors.country}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("state")}>
                <FormLabel fontSize="sm">{t("forms.state")}</FormLabel>
                <Input {...field("state")} maxLength={100} />
                <FormErrorMessage>{errors.state}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("city")}>
                <FormLabel fontSize="sm">{t("forms.city")}</FormLabel>
                <Input {...field("city")} maxLength={100} />
                <FormErrorMessage>{errors.city}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("postalCode")}>
                <FormLabel fontSize="sm">{t("forms.postalCode")}</FormLabel>
                <Input {...field("postalCode")} maxLength={20} />
                <FormErrorMessage>{errors.postalCode}</FormErrorMessage>
              </FormControl>
            </SimpleGrid>
            <FormControl isRequired isInvalid={invalid("street")} mt={4}>
              <FormLabel fontSize="sm">{t("forms.street")}</FormLabel>
              <Input {...field("street")} maxLength={200} />
              <FormErrorMessage>{errors.street}</FormErrorMessage>
            </FormControl>
          </Section>

          <Section title={t("apartments.amenities")} description={t("apartments.form.amenitiesHint")}>
            <CheckboxGroup value={values.amenities} onChange={(amenities) => setValues((v) => ({ ...v, amenities }))}>
              <SimpleGrid columns={{ base: 1, sm: 2, md: 3 }} spacingX={4} spacingY={3}>
                {HOTEL_SERVICE_TYPES.map((type) => {
                  const { label, icon } = serviceInfo(type);
                  return (
                    <Checkbox key={type} value={type}>
                      <HStack spacing={2}>
                        <Icon as={icon} color="gray.500" boxSize={3.5} />
                        <Text fontSize="sm">{label}</Text>
                      </HStack>
                    </Checkbox>
                  );
                })}
              </SimpleGrid>
            </CheckboxGroup>
          </Section>

          <Section title={t("forms.photos")} description={t("apartments.form.photosHint")}>
            <FormControl isRequired={!isEdit} isInvalid={invalid("images")}>
              <ImagePicker files={files} onChange={setFiles} existing={existingImages} isInvalid={invalid("images")} />
              <FormErrorMessage>{errors.images}</FormErrorMessage>
            </FormControl>
          </Section>
        </Stack>

        {/* Contacts + save */}
        <Stack spacing={6} position={{ lg: "sticky" }} top="88px">
          <Section title={t("apartments.form.contacts")} description={t("apartments.form.contactsHint")}>
            <Stack spacing={3} fontSize="sm">
              {[
                [FaUser, `${user?.firstName ?? ""} ${user?.lastName ?? ""}`.trim()],
                [FaEnvelope, user?.email],
                [FaPhone, user?.phoneNumber],
              ].map(([icon, value], i) => (
                <HStack key={i} spacing={3}>
                  <Icon as={icon} color="brand.400" />
                  <Text color={value ? "gray.700" : "gray.400"}>{value || t("apartments.form.notSet")}</Text>
                </HStack>
              ))}
            </Stack>
            <Stack spacing={4} mt={5}>
              <FormControl isInvalid={invalid("telegram")}>
                <FormLabel fontSize="sm">{t("apartments.form.telegram")}</FormLabel>
                <InputGroup>
                  <InputLeftAddon>
                    <FaTelegramPlane />
                  </InputLeftAddon>
                  <Input {...field("telegram")} placeholder="@username" />
                </InputGroup>
                <FormErrorMessage>{errors.telegram}</FormErrorMessage>
              </FormControl>
              <FormControl isInvalid={invalid("instagram")}>
                <FormLabel fontSize="sm">{t("apartments.form.instagram")}</FormLabel>
                <InputGroup>
                  <InputLeftAddon>
                    <FaInstagram />
                  </InputLeftAddon>
                  <Input {...field("instagram")} placeholder="@username" />
                </InputGroup>
                <FormErrorMessage>{errors.instagram}</FormErrorMessage>
              </FormControl>
            </Stack>
          </Section>

          <Box bg="white" borderRadius="card" boxShadow="card" p={5}>
            {error && (
              <Alert status="error" borderRadius="md" mb={4} fontSize="sm">
                <AlertIcon />
                {error}
              </Alert>
            )}
            <Button type="submit" size="lg" w="full" colorScheme="accent" isLoading={saving} loadingText={files.length ? t("forms.uploadingPhotos") : t("forms.savingEllipsis")}>
              {isEdit ? t("forms.saveChanges") : t("apartments.form.publish")}
            </Button>
            <Flex justify="center" mt={2}>
              <Button as={RouterLink} to={isEdit ? `/apartments/${apartmentId}` : "/apartments"} variant="link" size="sm">
                {t("common.cancel")}
              </Button>
            </Flex>
          </Box>
        </Stack>
      </Grid>
    </Box>
  );
}

export default ApartmentForm;
